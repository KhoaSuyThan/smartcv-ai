-- =============================================================================
-- SCRIPT SEEDING DỮ LIỆU THỰC TẾ: 325 VIỆC LÀM & ĐỐI TÁC DOANH NGHIỆP SMARTCV
-- Nguồn: Dữ liệu chuẩn hóa 325 JD Khoa CNTT HUTECH & IT Open Day (jd_master_325.json)
-- Ngày tạo: 26/10/2026
-- An toàn: Tự động kiểm tra chống trùng lặp (Idempotent), bảo toàn dữ liệu hiện có
-- =============================================================================
USE DoAnWebCS;
GO

-- 1. ĐẢM BẢO CÓ ÍT NHẤT 1 TÀI KHOẢN RECRUITER ĐỂ GẮN KHÓA NGOẠI
DECLARE @DefaultRecruiterID INT;
SELECT TOP 1 @DefaultRecruiterID = UserID FROM Users WHERE Role = 'Recruiter';
IF @DefaultRecruiterID IS NULL
BEGIN
    SELECT TOP 1 @DefaultRecruiterID = UserID FROM Users;
END
IF @DefaultRecruiterID IS NULL
BEGIN
    -- Tạo tài khoản Recruiter mặc định nếu DB hoàn toàn chưa có User
    INSERT INTO Users (FullName, Email, PasswordHash, Role, CreatedAt)
    VALUES (N'Nhà Tuyển Dụng HUTECH Partner', 'recruiter.partner@smartcv.vn', 'AQAAAAIAAYagAAAAE...', 'Recruiter', GETDATE());
    SET @DefaultRecruiterID = SCOPE_IDENTITY();
END
PRINT N'Using RecruiterID: ' + CAST(@DefaultRecruiterID AS NVARCHAR(20));
GO

-- 2. NẠP DANH MỤC CÁC CÔNG TY ĐỐI TÁC THỰC TẾ (NẾU CHƯA CÓ)
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'FPT Telecom')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'FPT Telecom', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14632259-it-open-day-2026-tap-doan-fpt-thong-bao-tuyen-dung', N'Công ty TTI - Lô A3.1, Khu A3, Đường D2 & N2, KCN Tân Phú Trung, Xã Củ Chi, HCM', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TNHH Hitachi Digital Services Việt Nam')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TNHH Hitachi Digital Services Việt Nam', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14632166-it-open-day-2026-cong-ty-tnhh-hitachi-digital-services-viet-nam-thong-bao-tuyen-dung', N'Tòa nhà Helios, Công viên Phần mềm Quang Trung (QTSC), Phường Trung Mỹ Tây, TP.HCM', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'QUAPP INC.')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'QUAPP INC.', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14631986-it-open-day-2026-quapp-inc-thong-bao-tuyen-dung', N'', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TNHH XSUNT (XSUNT Vietnam)')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TNHH XSUNT (XSUNT Vietnam)', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14631858-it-open-day-2026-cong-ty-xsunt-thong-bao-tuyen-dung', N'', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty KMS Technology')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty KMS Technology', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14631928-it-open-day-2026-cong-ty-kms-technology-thong-bao-tuyen-dung', N'', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TNHH Giải pháp Phần mềm Tường Minh')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TNHH Giải pháp Phần mềm Tường Minh', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14632258-it-open-day-2026-tma-thong-bao-tuyen-dung', N'', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TNHH Giáo Dục Bách Khải')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TNHH Giáo Dục Bách Khải', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14632137-it-open-day-2026-neo-thong-bao-tuyen-dung', N'', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Cổ phần Dịch vụ Trực tuyến Cộng Đồng Việt')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Cổ phần Dịch vụ Trực tuyến Cộng Đồng Việt', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14632015-it-open-day-2026-payoo-thong-bao-tuyen-dung', N'', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Phần mềm Odyssey')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Phần mềm Odyssey', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14631936-it-open-day-2026-cong-ty-phan-mem-odyssey-thong-bao-tuyen-dung', N'', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TNHH VTI Education')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TNHH VTI Education', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14631786-it-open-day-2026-cong-ty-co-phan-vti-thong-bao-tuyen-dung', N'Đà Nẵng, TP.HCM', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Cổ phần R2S')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Cổ phần R2S', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14631940-it-open-day-2026-cong-ty-co-phan-r2s-thong-bao-tuyen-dung', N'', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Cổ phần Tập đoàn C.T')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Cổ phần Tập đoàn C.T', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14631880-it-open-day-2026-ct-group-thong-bao-tuyen-dung', N'', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14632106-it-open-day-2026-ngan-hang-thuong-mai-co-phan-sai-gon-thuong-tin-thong-bao-tuyen-dung', N'', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'MebiSoft')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'MebiSoft', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14632048-it-open-day-202-cong-ty-tnhh-thuong-mai-dich-vu-giai-phap-viet-thong-bao-tuyen-dung', N'', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'TrueCommerce Viet Nam')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'TrueCommerce Viet Nam', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14631898-it-open-day-2026-truecommerce-viet-nam-thong-bao-tuyen-dung', N'Tòa nhà Helios, Khu Công viên Phần mềm Quang Trung, Phường Trung Mỹ Tây', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Cổ phần IVS (Individual Systems JSC)')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Cổ phần IVS (Individual Systems JSC)', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14631941-it-open-day-2026-cong-ty-co-phan-ivs-thong-bao-tuyen-dung', N'Số 180 – 182 Lý Chính Thắng, Phường Nhiêu Lộc, TP. Hồ Chí Minh', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Cổ phần Hạ tầng Viễn thông CMC')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Cổ phần Hạ tầng Viễn thông CMC', N'https://www.hutech.edu.vn/khoacntt/tuyen-dung/14632165-it-open-day-2026-cong-ty-co-phan-ha-tang-vien-thong-cmc-thong-bao-tuyen-dung', N'Việt Nam (Hạ tầng ISP / Data Center)', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Cổ phần Giải Pháp CareerViet')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Cổ phần Giải Pháp CareerViet', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TNHH Phần mềm FPT')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TNHH Phần mềm FPT', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TNHH Lập trình & Công nghệ CyberSoft')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TNHH Lập trình & Công nghệ CyberSoft', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Payoo')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Payoo', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Cổ phần PCL Én Việt')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Cổ phần PCL Én Việt', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Cổ phần Fujinet Systems')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Cổ phần Fujinet Systems', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Học viện Sáng tạo Công nghệ TEKY')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Học viện Sáng tạo Công nghệ TEKY', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TNHH Tư vấn Giải pháp ECOTECH 2A')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TNHH Tư vấn Giải pháp ECOTECH 2A', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Cổ phần Tmark')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Cổ phần Tmark', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Gateway')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Gateway', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'CT GROUP')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'CT GROUP', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty XSUNT')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty XSUNT', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TNHH Hệ thống Thông tin FPT (FPT IS)')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TNHH Hệ thống Thông tin FPT (FPT IS)', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Alta Group')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Alta Group', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Alta Software')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Alta Software', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Workit')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Workit', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty R2S')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty R2S', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty HQSoft')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty HQSoft', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty LẠC VIỆT')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty LẠC VIỆT', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty DI ĐỘNG VIỆT')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty DI ĐỘNG VIỆT', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'TẬP ĐOÀN VIỆT ÚC TUYỂN DỤNG')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'TẬP ĐOÀN VIỆT ÚC TUYỂN DỤNG', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Cty TNHH HQSoft tuyển dụng')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Cty TNHH HQSoft tuyển dụng', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TNHH Công nghệ VIHAT tuyển dụng')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TNHH Công nghệ VIHAT tuyển dụng', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TNHH MTV Dịch Vụ Viễn Thông Phương Nam (Đối tác độc quyền của FPT Telecom)')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TNHH MTV Dịch Vụ Viễn Thông Phương Nam (Đối tác độc quyền của FPT Telecom)', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'VNPT TP. Hồ Chí Minh')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'VNPT TP. Hồ Chí Minh', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty VietJapan Partner')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty VietJapan Partner', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty DXC Technology')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty DXC Technology', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Trung Tâm Tin Học ĐH Khoa Học Tự Nhiên')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Trung Tâm Tin Học ĐH Khoa Học Tự Nhiên', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty KNOWLEDGE EDGE')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty KNOWLEDGE EDGE', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Tập đoàn Huawei')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Tập đoàn Huawei', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TENDA')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TENDA', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Phòng Đào tạo - Khảo thí HUTECH')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Phòng Đào tạo - Khảo thí HUTECH', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Cổ phần Thế giới di động')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Cổ phần Thế giới di động', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Công nghệ Anh Quân')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Công nghệ Anh Quân', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Trung tâm Tin học ĐH Khoa học Tự nhiên')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Trung tâm Tin học ĐH Khoa học Tự nhiên', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Cổ phần Tin học Lạc Việt')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Cổ phần Tin học Lạc Việt', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Cổ phần Công nghệ Liên Phát')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Cổ phần Công nghệ Liên Phát', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TNHH TM DV Giải pháp Việt (vHost)')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TNHH TM DV Giải pháp Việt (vHost)', N'', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TO SOLUTIONS Viet Nam')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TO SOLUTIONS Viet Nam', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14609150-it-open-day-2023-cong-ty-to-solutions-viet-nam-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty BITTO Solution')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty BITTO Solution', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14609149-it-open-day-2023-cong-ty-bitto-solution-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty FUJINET SYSTEMS')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty FUJINET SYSTEMS', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14609109-it-open-day-2023-cong-ty-fujinet-systems-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty OpenWay')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty OpenWay', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14609071-it-open-day-2023-cong-ty-openway-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty FPT IS')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty FPT IS', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14609063-it-open-day-2023-cong-ty-fpt-is-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty VTI Academy')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty VTI Academy', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14609062-it-open-day-2023-cong-ty-vti-academy-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'CÔNG TY FUJINET SYSTEMS A')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'CÔNG TY FUJINET SYSTEMS A', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14603880-tin-tuyen-dung-cong-ty-fujinet-systems-athong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'CÔNG TY TNHH ALIVE VIỆT NAM THÔNG BẢO')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'CÔNG TY TNHH ALIVE VIỆT NAM THÔNG BẢO', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14603428-cong-ty-tnhh-alive-viet-nam-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'CÔNG TY FUJINET')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'CÔNG TY FUJINET', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14603230-tin-tuyen-dung-cong-ty-fujinet-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'BỆNH VIỆN JW HÀN QUỐC')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'BỆNH VIỆN JW HÀN QUỐC', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14601803-tin-tuyen-dung-benh-vien-jw-han-quoc-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'CÔNG TY CP QUỐC TẾ ECOZEN')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'CÔNG TY CP QUỐC TẾ ECOZEN', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14601662-tin-tuyen-dung-cong-ty-cp-quoc-te-ecozen-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty cổ phần dịch vụ công nghệ tin học HPT')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty cổ phần dịch vụ công nghệ tin học HPT', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14601130-tin-tuyen-dung-cong-ty-co-phan-dich-vu-cong-nghe-tin-hoc-hpt-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty VIETBANK')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty VIETBANK', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600997-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-vietbank-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty FPT Information System HCM')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty FPT Information System HCM', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600952-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-fpt-information-system-hcm-thong-bao-tuyen-d', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty HCL')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty HCL', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600691-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-hcl-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty SHAREWORK')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty SHAREWORK', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600693-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-sharework-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty GETJOB & TECHSEED')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty GETJOB & TECHSEED', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600664-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-getjob-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Lạc Việt')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Lạc Việt', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600610-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-lac-viet-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty FPT Software HCM')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty FPT Software HCM', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600607-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-fpt-software-hcm-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty BITTO SOLUTION')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty BITTO SOLUTION', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600589-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-bitto-solution-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Tin')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Tin', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600559-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-alta-software', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TPS Software')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TPS Software', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600548-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-tps-software-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty HQ SOFT')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty HQ SOFT', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600546-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-hq-soft-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty CITY NOW')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty CITY NOW', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600481-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-city-now-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty KDDI')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty KDDI', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600467-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-kddi-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty TO SOLUTIONS')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty TO SOLUTIONS', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600466-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-to-solution-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty Xboss')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty Xboss', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600457-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2022-cong-ty-xboss-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Cmc Tssg')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Cmc Tssg', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14600143-cmc-tssg-tuyen-dung-fresher-database-admin', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty CMC TSSG')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty CMC TSSG', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14591298-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2021-cong-ty-cmc-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty MINERVA')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty MINERVA', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14591258-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2021-cong-ty-minerva-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Ngân hàng VIETBANK')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Ngân hàng VIETBANK', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14591193-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2021-ngan-hang-vietbank-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty VIHAT')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty VIHAT', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14591121-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2021-cong-ty-vihat-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty LIFULL')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty LIFULL', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14591117-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2021-cong-ty-lifull-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty E-GROUPS')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty E-GROUPS', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14591114-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2021-cong-ty-e-group-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'CÔNG TY TO SOLUTIONS')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'CÔNG TY TO SOLUTIONS', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14591091-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2021-cong-ty-to-solutions-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'CÔNG TY KDDI')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'CÔNG TY KDDI', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14591086-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2021-cong-ty-kddi-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'CÔNG TY FSoft')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'CÔNG TY FSoft', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14591085-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2021-cong-ty-fsoft-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'CÔNG TY FIS')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'CÔNG TY FIS', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14591084-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2021-cong-ty-fis-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'CÔNG TY HITACHI VANTARA')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'CÔNG TY HITACHI VANTARA', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14591083-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2021-cong-ty-hitachi-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty AIT')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty AIT', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14591067-tin-tuyen-dung-tai-ngay-hoi-hutech-it-open-2021-cong-ty-ait-thong-bao-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Lac Viet')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Lac Viet', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14586051-lac-viet-tuyen-dung-nhan-vien-sales', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Doanh nghiệp Đối tác HUTECH')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Doanh nghiệp Đối tác HUTECH', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14583721-fujinet-tuyen-fresher-developers-net-java', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Cty Fujinet')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Cty Fujinet', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14576456-cty-fujinet-tuyen-dung-lap-trinh-vien', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Alive Viet Nam')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Alive Viet Nam', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14571123-alive-viet-nam-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Công ty CP DMSPro tuyển cộng tác viên')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Công ty CP DMSPro tuyển cộng tác viên', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14570139-cong-ty-cp-dmspro-tuyen-cong-tac-vien', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Cty Mitek')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Cty Mitek', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14563002-cty-mitek-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Name = N'Cty Tnhh Phan Mem Nhan Hoa Cn Tphcm')
BEGIN
    INSERT INTO Companies (Name, Website, Address, Industry, CreatedAt)
    VALUES (N'Cty Tnhh Phan Mem Nhan Hoa Cn Tphcm', N'https://www.hutech.edu.vn/khoacntt/doanh-nghiep/tuyen-dung/14562953-cty-tnhh-phan-mem-nhan-hoa-cn-tphcm-tuyen-dung', N'TP. Hồ Chí Minh, Việt Nam', N'Công nghệ thông tin / Phần mềm', GETDATE());
END
GO

-- 3. NẠP 325 VIỆC LÀM CHUẨN HÓA VÀO BẢNG JOBS
DECLARE @RecruiterID INT;
SELECT TOP 1 @RecruiterID = UserID FROM Users WHERE Role = 'Recruiter';
IF @RecruiterID IS NULL SELECT TOP 1 @RecruiterID = UserID FROM Users;

-- Job #001: Network Engineer (FPT Telecom)
DECLARE @CId_1 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'FPT Telecom');
IF @CId_1 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Network Engineer' AND CompanyID = @CId_1)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Network Engineer', N'MÔ TẢ CÔNG VIỆC:
- Phối hợp với các nhà cung cấp thực hiện cấu hình các thiết bị mạng .
- Hỗ trợ đội IT trụ sở thực hiện cấu hình từ xa.
- Kiểm tra, đánh nhãn các thiết bị trong phòng server theo sơ đồ thiết kế và cập nhật lại các bố trí tủ Rack.
- Hỗ trợ kiểm tra thiết bị mới từ cơ sở/nhà cung cấp, kiểm tra khi nhập kho.
- Cấu hình thiết bị mạng (Cisco Router, Fortinet Firewall, Cisco and Ruckus Switch, Cisco, Fortinet, Ruckus wifi system)
- Khắc phục các sự cố về mạng và vấn đề Wifi.
- Phối hợp với người dùng, IT trụ sở và nhà cung cấp khắc phục các sự cố trong quá trình triển khai và vận hành.
- Hàng ngày kiểm tra các thiết bị trong phòng máy chủ, các thiết bị mạng lõi, đường truyền internet và báo cáo cho đội IT trụ sở.
- Hỗ trợ người dùng cá nhân thông qua các kênh hỗ trợ (online/offline) ở mọi thời điển user yêu cầu.
- Báo cáo công việc tuần, tháng cho cấp trên.
- Thực hiện các công việc khác theo yêu cầu của trưởng bộ phận.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Làm việc cố định tại công ty khách hàng: Công ty TTI - Lô A3.1, Khu A3, Đường D2 & N2, KCN Tân Phú Trung, Xã Củ Chi, HCM
- Cơ hội đào tạo, phát triển và thăng tiến.
- Khen thưởng lương tháng 13, thưởng hiệu quả công việc, thưởng theo kết quả kinh doanh chung của Công ty.
- Chế độ nghỉ phép 12 ngày/năm và nghỉ mát, teambuilding cùng nhiều trải nghiệm với các CLB sở thích, chuyên môn, thể dục thể thao...
- Chế độ bảo hiểm: BHYT, BHXH, BHTN và khám sức khỏe định kỳ.
- Đặc biệt chính sách bảo hiểm PNC Care dành riêng cho CBNV Phương Nam.
- Các chế độ khác: Theo Luật Lao động Việt Nam và Quy định tài chính của công ty.
- Thuộc biên chế công ty TNHH MTV DV Viễn thông Phương Nam (Đối tác độc quyền của FPT Telecom).', N'YÊU CẦU ỨNG VIÊN:
- Nam ưu tiên dưới 35 tuổi, có 1 - 2 năm kinh nghiệm ở vị trí tương đương
- Tốt nghiệp Cao đẳng, Đại học chuyên ngành Công nghệ thông tin, Quản trị mạng, Điện tử viễn thông,...
- Nắm vững về các loại đường truyền internet: FTTH, Leaseline, MPLS...
- Ưu tiên ứng viên có chứng chỉ quốc tế như CCNA/CCNP/MCSA/MCSE/...
- Có kiến thức và hiểu biết các loại cáp quang (SM/MM), dây nhảy quang...
- Có kỹ năng và kinh nghiệm trong việc khắc phục sự cố mạng và sự cố wifi, camera...
- Tiếng Anh cơ bản. Có tư duy luôn lấy khách hàng làm trọng tâm.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_1, N'Công ty TTI - Lô A3.1, Khu A3, Đường D2 & N2, KCN Tân Phú Trung, Xã Củ Chi, HCM', 1);
END

-- Job #002: Cloud Engineer (Công ty TNHH Hitachi Digital Services Việt Nam)
DECLARE @CId_2 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Hitachi Digital Services Việt Nam');
IF @CId_2 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Cloud Engineer' AND CompanyID = @CId_2)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Cloud Engineer', N'MÔ TẢ CÔNG VIỆC:
- Chúng tôi đang tìm kiếm các sinh viên ngành Khoa học Máy tính / CNTT có động lực, đam mê về Kỹ thuật Đám mây (Cloud Engineering)
- Phát triển Không máy chủ (Serverless Development), DevOps và AIOps.
- Bạn sẽ làm việc trực tiếp với các kỹ sư giàu kinh nghiệm để xây dựng các giải pháp cloud-native, tự động hóa vận hành và áp dụng AI Tạo sinh (Generative AI) vào môi trường doanh nghiệp thực tế.
- Sử dụng Azure/GitHub Copilot để tạo các template hạ tầng (Terraform/Bicep).
- Thực hiện phân tích log, khắc phục sự cố và tinh chỉnh hiệu suất với sự hỗ trợ của AI.
- Thiết kế kiến trúc đám mây tối ưu với sự hỗ trợ của AI.
- Sử dụng AI để tương quan cảnh báo, phát hiện bất thường và tóm tắt nguyên nhân gốc rễ.
- Tạo các runbook tự động, script vận hành và tài liệu kỹ thuật.', N'YÊU CẦU ỨNG VIÊN:
- Hiểu biết cơ bản về nền tảng đám mây, hệ điều hành, mạng (networking) và scripting.
- Làm quen với bất kỳ ngôn ngữ lập trình nào (Python, JavaScript, C#, v.v.).
- Đã từng tiếp xúc với các công cụ AI (ChatGPT, Copilot, v.v.) là một lợi thế.
- Ham học hỏi, chủ động, chú ý đến chi tiết.
- Kỹ năng giao tiếp và làm việc nhóm tốt.
- Tư duy giải quyết vấn đề vững vàng.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_2, N'Tòa nhà Helios, Công viên Phần mềm Quang Trung (QTSC), Phường Trung Mỹ Tây, TP.HCM', 1);
END

-- Job #003: Fullstack Developer (QUAPP INC.)
DECLARE @CId_3 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'QUAPP INC.');
IF @CId_3 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Fullstack Developer' AND CompanyID = @CId_3)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Fullstack Developer', N'MÔ TẢ CÔNG VIỆC:
- Phát triển các tính năng mới cho Web Application (Frontend & Backend).
- Tham gia thiết kế cơ sở dữ liệu và tối ưu hóa hiệu suất hệ thống.
- Phối hợp cùng đội ngũ Product để đưa ra các giải pháp kỹ thuật tối ưu.
- Viết code sạch (Clean Code), dễ bảo trì và thực hiện Unit Test.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được đào tạo bài bản bởi các chuyên gia giàu kinh nghiệm (Mentorship).
- Làm việc trong môi trường đề cao tư duy logic và sự sáng tạo.
- Cơ hội trở thành nhân viên chính thức sau kỳ thực tập.
- Hỗ trợ chi phí thực tập và các phúc lợi khác của công ty.', N'YÊU CẦU ỨNG VIÊN:
- Nền tảng: Sinh viên năm 3, 4 hoặc mới tốt nghiệp chuyên ngành CNTT, Khoa học máy tính hoặc tương đương.
- Tư duy: Nắm vững cấu trúc dữ liệu, giải thuật và lập trình hướng đối tượng (OOP).
- Kỹ thuật: Có kiến thức cơ bản về một trong các stack (NodeJS/Python/Java/Go cho Backend; React/Vue/Next.js cho Frontend).
- Ngoại ngữ: Đọc hiểu tài liệu chuyên ngành bằng tiếng Anh. Ưu tiên ứng viên biết tiếng Nhật.
- Điểm cộng đặc biệt: Từng đạt giải tại ICPC, OLP Tin học, PROCON hoặc các cuộc thi lập trình thi đấu.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_3, N'TP. Hồ Chí Minh', 1);
END

-- Job #004: AI Developer (Công ty TNHH XSUNT (XSUNT Vietnam))
DECLARE @CId_4 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH XSUNT (XSUNT Vietnam)');
IF @CId_4 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'AI Developer' AND CompanyID = @CId_4)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'AI Developer', N'MÔ TẢ CÔNG VIỆC:
- Tham gia nghiên cứu và phát triển các dự án AI cốt lõi của công ty.
- Hỗ trợ phát triển các ứng dụng dựa trên mô hình AI, tích hợp với các module thuật toán; hoàn thành việc viết code, kiểm thử (testing) và gỡ lỗi (debugging) cho các module chức năng.
- Tham gia phân tích yêu cầu và thiết kế nguyên mẫu (prototype) cho các sản phẩm AI; phối hợp cùng nhóm để hoàn thiện quy trình lặp lại (iteration) và tối ưu hóa sản phẩm.
- Hỗ trợ xây dựng và duy trì môi trường phát triển ứng dụng AI nhằm đảm bảo quy trình phát triển diễn ra suôn sẻ.
- Tổng hợp, sắp xếp tài liệu phát triển và hướng dẫn sử dụng; hợp tác với đội ngũ kiểm thử để hoàn thành việc xác minh chức năng của sản phẩm.', N'YÊU CẦU ỨNG VIÊN:
- Chuyên ngành Khoa học Máy tính, Trí tuệ Nhân tạo, Dữ liệu lớn (Big Data), Toán học, Thống kê hoặc các lĩnh vực liên quan.
- Thành thạo ngôn ngữ lập trình Python, nắm vững các cấu trúc dữ liệu cơ bản và các thuật toán thông dụng.
- Đam mê lĩnh vực AI, có nền tảng chuyên môn vững chắc và sẵn sàng học hỏi các công nghệ mới.
- Tư duy logic tốt, có khả năng giải quyết vấn đề và tinh thần làm việc nhóm; làm việc có trách nhiệm và chủ động.
- Có khả năng làm việc bằng tiếng Anh là một lợi thế.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_4, N'TP. Hồ Chí Minh', 1);
END

-- Job #005: Business Analyst (Công ty KMS Technology)
DECLARE @CId_5 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty KMS Technology');
IF @CId_5 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Business Analyst' AND CompanyID = @CId_5)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Business Analyst', N'MÔ TẢ CÔNG VIỆC:
- Làm đầu mối liên lạc và trao đổi trực tiếp với các đối tác phía khách hàng.
- Đánh giá nhu cầu kinh doanh và các quy trình nghiệp vụ (hiện tại và tương lai) của khách hàng.
- Phỏng vấn các chuyên gia lĩnh vực (domain experts) phía khách hàng để nắm bắt kiến thức chuyên môn.
- Nghiên cứu sản phẩm và phân tích đối thủ cạnh tranh để hiểu rõ tính năng, chức năng của sản phẩm.
- Tài liệu hóa tầm nhìn sản phẩm (Product Vision) và phạm vi phát hành (Release Scope).
- Tư vấn và quản lý danh mục sản phẩm (backlog prioritization) cùng khách hàng để tối ưu hóa hiệu quả bàn giao.
- Viết tài liệu chi tiết về yêu cầu kinh doanh (Requirement specifications) và xác định các thuộc tính chất lượng, ràng buộc phi chức năng.
- Tham gia rà soát chéo (peer review) để đảm bảo yêu cầu được hiểu chính xác và là đầu mối làm rõ yêu cầu cho đội ngũ phát triển.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên mới tốt nghiệp Cử nhân chuyên ngành CNTT, Khoa học máy tính, Kỹ thuật phần mềm hoặc liên quan (kinh nghiệm dưới 1 năm).', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_5, N'TP. Hồ Chí Minh', 1);
END

-- Job #006: Backend Developer (Công ty TNHH Giải pháp Phần mềm Tường Minh)
DECLARE @CId_6 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Giải pháp Phần mềm Tường Minh');
IF @CId_6 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Backend Developer' AND CompanyID = @CId_6)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Backend Developer', N'Trao đổi chi tiết khi phỏng vấn.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp ngành CNTT, Toán-Tin, KHMT, ĐTVT ....
- GPA >= 7.5/10
- Tiếng Anh tốt (TOEIC >=700)
- Sử dụng thành thạo 1 ngôn ngữ lập trình', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_6, N'TP. Hồ Chí Minh', 1);
END

-- Job #007: Network Engineer (Công ty TNHH Giáo Dục Bách Khải)
DECLARE @CId_7 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Giáo Dục Bách Khải');
IF @CId_7 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Network Engineer' AND CompanyID = @CId_7)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Network Engineer', N'MÔ TẢ CÔNG VIỆC:
- Được đào tạo kỹ năng nghề nghiệp như Network fundamentals, troubleshooting, quy trình vận hành IT để đáp ứng nhu cầu doanh nghiệp tại NEO Training Center.
- Tham gia triển khai thực tế hệ thống mạng tại doanh nghiệp đối tác.
- Có cơ hội tham quan và trải nghiệm thực tế phòng điều hành mạng (NOC) tại KDDI Vietnam.
- Thi công triển khai hạ tầng mạng, lắp đặt di dời phòng Server.
- Hỗ trợ người dùng xử lý các sự cố phần mềm, phần cứng, mạng như LAN/WiFi, máy in, email, account.
- Cài đặt, cấu hình hệ điều hành Windows/Linux cơ bản và phần mềm văn phòng.
- Quản lý tài khoản người dùng như AD, email nội bộ nếu có.
- Ghi nhận và xử lý ticket hỗ trợ theo quy trình.
- Giám sát hệ thống mạng bao gồm router, switch, firewall, server.
- Theo dõi cảnh báo từ hệ thống monitoring như Zabbix, PRTG, SolarWinds.
- Phát hiện, phân tích và báo cáo sự cố mạng.
- Hỗ trợ xử lý sự cố cơ bản theo SOP (Standard Operating Procedure).
- Thực hiện báo cáo vận hành định kỳ.
- Có khả năng làm việc nhóm và tuân thủ quy trình.
- Ưu tiên ứng viên đã học hoặc đang học CCNA / Network Basic.
- Ưu tiên ứng viên có lab thực hành như Packet Tracer, GNS3, EVE-NG.', N'YÊU CẦU ỨNG VIÊN:
- Là sinh viên năm 3, năm 4 các ngành: CNTT, An toàn thông tin, Mạng máy tính hoặc liên quan.
- Có kiến thức nền tảng về Mạng máy tính như TCP/IP, OSI, VLAN, IP Addressing.
- Có kiến thức về hệ điều hành Windows / Linux cơ bản.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_7, N'TP. Hồ Chí Minh', 1);
END

-- Job #008: Cybersecurity Engineer (Công ty TNHH Giáo Dục Bách Khải)
DECLARE @CId_8 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Giáo Dục Bách Khải');
IF @CId_8 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Cybersecurity Engineer' AND CompanyID = @CId_8)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Cybersecurity Engineer', N'MÔ TẢ CÔNG VIỆC:
- Được đào tạo kiến thức và kỹ năng thực tế về Cyber Security như Network Security, System Security, SOC, SIEM nhằm đáp ứng nhu cầu doanh nghiệp.
- Tham gia triển khai, vận hành các hệ thống bảo mật cơ bản trong môi trường lab và thực tế.
- Có cơ hội tham quan và trải nghiệm môi trường vận hành hệ thống mạng và bảo mật tại doanh nghiệp (NOC/SOC).
- Giám sát hệ thống bảo mật thông qua các công cụ SIEM như Wazuh, ELK, Splunk.
- Phân tích log từ hệ thống server, network, firewall để phát hiện bất thường.
- Hỗ trợ phát hiện các hình thức tấn công phổ biến như Brute-force, Port scanning, Malware cơ bản.
- Tham gia cấu hình và tìm hiểu các giải pháp bảo mật như Firewall, IDS/IPS, VPN, Access Control.
- Hỗ trợ thực hiện kiểm tra lỗ hổng bằng các công cụ như Nmap, OpenVAS.
- Thực hành các lab mô phỏng tấn công và phòng thủ.
- Viết báo cáo kết quả phân tích và đề xuất hướng xử lý..

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được đào tạo bài bản theo lộ trình nghề nghiệp.
- Được tham gia dự án thực tế.
- Có cơ hội trở thành nhân viên chính thức.
- Được hỗ trợ định hướng CV – phỏng vấn.
- Mở rộng network nghề nghiệp với doanh nghiệp.', N'Tốt nghiệp chuyên ngành CNTT hoặc tương đương.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_8, N'TP. Hồ Chí Minh', 1);
END

-- Job #009: Cloud Engineer (Công ty TNHH Giáo Dục Bách Khải)
DECLARE @CId_9 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Giáo Dục Bách Khải');
IF @CId_9 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Cloud Engineer' AND CompanyID = @CId_9)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Cloud Engineer', N'MÔ TẢ CÔNG VIỆC:
- Được đào tạo kiến thức nền tảng về Cloud (AWS/Azure) theo lộ trình thực tế.
- Tham gia triển khai các dịch vụ Cloud cơ bản: EC2, S3, VPC, IAM.
- Hỗ trợ cấu hình hệ thống Cloud, monitoring và tối ưu chi phí.
- Tham gia các dự án triển khai Cloud thực tế cùng mentor.', N'YÊU CẦU ỨNG VIÊN:
- Là sinh viên năm 3, năm 4 ngành CNTT/ATTT.
- Có kiến thức cơ bản về Mạng, trong đó VPC, subnet là lợi thế.
- Có kiến thức Linux cơ bản.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_9, N'TP. Hồ Chí Minh', 1);
END

-- Job #010: Android Developer (Công ty Cổ phần Dịch vụ Trực tuyến Cộng Đồng Việt)
DECLARE @CId_10 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Dịch vụ Trực tuyến Cộng Đồng Việt');
IF @CId_10 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Android Developer' AND CompanyID = @CId_10)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Android Developer', N'MÔ TẢ CÔNG VIỆC:
- Phát triển và duy trì ứng dụng Android, đảm bảo hiệu năng và trải nghiệm người dùng.
- Phối hợp với team Product/Design để triển khai tính năng mới và tối ưu kiến trúc ứng dụng.
- Cập nhật các công nghệ và xu hướng mới trong phát triển Android.
- Tìm kiếm, duy trì và phát triển mối quan hệ với các đối tác doanh nghiệp cho các giải pháp thanh toán của Payoo.
- Tham gia xây dựng hợp đồng, phụ lục và các tài liệu liên quan đến đối tác.
- Nghiên cứu, đề xuất kế hoạch phát triển sản phẩm dịch vụ mới.', N'YÊU CẦU ỨNG VIÊN:
- Kiến thức cơ bản về Java/Kotlin.
- Ưu tiên ứng viên hiểu biết về MVVM, MVI, Jetpack Compose hoặc bảo mật ứng dụng.
- Sinh viên năm 3, 4 hoặc đã tốt nghiệp các ngành Kinh tế, QTKD, CNTT....
- Khả năng giao tiếp, thuyết phục và thuyết trình tốt.
- Tiếng Anh trình độ B trở lên và thành thạo MS Office.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_10, N'TP. Hồ Chí Minh', 1);
END

-- Job #011: Backend Developer (Công ty Cổ phần Dịch vụ Trực tuyến Cộng Đồng Việt)
DECLARE @CId_11 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Dịch vụ Trực tuyến Cộng Đồng Việt');
IF @CId_11 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Backend Developer' AND CompanyID = @CId_11)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Backend Developer', N'MÔ TẢ CÔNG VIỆC:
- Tham gia thiết kế, phát triển và triển khai các ứng dụng hoặc hệ thống phần mềm theo định hướng sản phẩm của Công ty. Viết mã nguồn sạch, dễ bảo trì, tuân thủ quy chuẩn coding convention và bảo mật. Phối hợp với nhóm QA, BA, UI/UX và các bên liên quan để đảm bảo chất lượng và tiến độ dự án.
- Theo dõi, phát hiện và khắc phục các lỗi kỹ thuật, đảm bảo hệ thống vận hành ổn định. Thực hiện tối ưu hiệu năng, refactor code khi cần thiết. Cập nhật, mở rộng chức năng của các module hiện hữu theo yêu cầu từ vận hành, kinh doanh hoặc khách hàng.
- Phối hợp với đội ngũ vận hành để xử lý các sự cố phát sinh trong môi trường production. Hỗ trợ các bộ phận nghiệp vụ trong quá trình kiểm thử, nghiệm thu, hoặc triển khai sản phẩm ra thị trường. Ghi nhận và đề xuất giải pháp phòng ngừa sự cố lặp lại.
- Hỗ trợ đồng nghiệp trong việc xử lý lỗi, debug, hoặc hướng dẫn kỹ thuật. Đóng góp vào tài liệu nội bộ, hướng dẫn kỹ thuật, hoặc tiêu chuẩn phát triển. Chủ động trao đổi kiến thức, chia sẻ kinh nghiệm trong nhóm hoặc các nhóm kỹ thuật.
- Hỗ trợ thiết kế các ấn phẩm marketing POSM: standee, banner, booth, backdrop…
- Thiết kế ấn phẩm nhận diện thương hiệu: profile, catalogue, brochure, flyer…
- Thiết kế digital marketing: banner quảng cáo, social media post, infographic, visual cho landing page, các chiến dịch khuyến mãi và sự kiện.
- Hỗ trợ các hoạt động truyền thông khác của bộ phận khi cần.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Trợ cấp: Có hỗ trợ trợ cấp và đóng dấu mộc thực tập cho sinh viên.
- Môi trường: Làm việc trong lĩnh vực Fintech năng động, tiếp cận công nghệ mới.
- Đào tạo: Tham gia các lớp nâng cao chuyên môn, kỹ năng và cập nhật công nghệ.
- Văn hóa: Chế độ teabreak, tiệc lễ hội và các hoạt động thể thao sôi nổi (chạy bộ, bóng đá, cầu lông...).', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Đại học/Cao đẳng chuyên ngành Công Nghệ Thông Tin, Kỹ Thuật Phần Mềm,… hoặc các chuyên ngành liên quan khác.
- Có kinh nghiệm lập trình với C#, .NET Core, xây dựng RESTful API.
- Có kiến thức làm việc với Entity Framework Core (EF Core) hoặc SQL Stored Procedure.
- Có hiểu biết về hệ quản trị cơ sở dữ liệu như PostgreSQL, SQL Server hoặc tương đương.
- Có kinh nghiệm làm việc với Redis (caching, tối ưu hiệu năng hệ thống).
- Hiểu rõ nguyên tắc lập trình hướng đối tượng (OOP) và các design pattern cơ bản.
- Có kiến thức về tối ưu hiệu năng, xử lý concurrency, transaction trong hệ thống backend.
- Biết sử dụng Git để quản lý source code.
- Khả năng phân tích, giải quyết vấn đề tốt và làm việc nhóm hiệu quả.
- Sinh viên năm 3, năm 4 các trường Đại học/Cao đẳng thuộc các chuyên ngành có liên quan: Thiết kế đồ họa, Mỹ thuật, Đa phương tiện…
- Sử dụng cơ bản các công cụ thiết kế: Adobe Illustrator, Photoshop…
- Có portfolio hoặc sản phẩm thiết kế.
- Tư duy thẩm mỹ, bố cục và màu sắc tốt.
- Thái độ cầu tiến, chăm chỉ, tinh thần trách nhiệm cao; quan tâm đến lĩnh vực marketing, thương mại điện tử, fintech.
- Khả năng làm việc độc lập và làm việc nhóm.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_11, N'Số 35 Đường Nguyễn Huệ, phường Sài Gòn, TP. Hồ Chí Minh, Việt Nam.', 1);
END

-- Job #012: Business Analyst (Công ty Phần mềm Odyssey)
DECLARE @CId_12 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Phần mềm Odyssey');
IF @CId_12 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Business Analyst' AND CompanyID = @CId_12)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Business Analyst', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ thu thập và lập tài liệu yêu cầu nghiệp vụ từ các bên liên quan.
- Phân tích quy trình kinh doanh và đề xuất các cải tiến.
- Hỗ trợ xây dựng tài liệu đặc tả chức năng và mô hình dữ liệu.
- Thực hiện phân tích dữ liệu để xác định các xu hướng và mô hình.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được làm việc trực tiếp trên các hệ thống và dự án thực tế.
- Nhận được sự hướng dẫn và cố vấn (mentorship) từ các chuyên gia giàu kinh nghiệm.
- Tiếp cận với các công cụ và khung làm việc (frameworks) hiện đại nhất.
- Cơ hội trở thành nhân viên chính thức sau kỳ thực tập dựa trên kết quả công việc.
- THÔNG TIN CHƯƠNG TRÌNH THỰC TẬP
- Thời gian thực tập: Từ 3 đến 6 tháng.
- Hình thức: Làm việc tại văn phòng hoặc làm việc từ xa (Onsite/Remote).
- Thời gian làm việc: Toàn thời gian (Full-time).', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên hoặc người mới tốt nghiệp ngành Quản trị kinh doanh, Hệ thống thông tin hoặc CNTT.
- Kỹ năng phân tích và giải quyết vấn đề tốt.
- Thành thạo Microsoft Excel và PowerPoint.
- Ưu tiên ứng viên biết sử dụng SQL, Tableau hoặc Power BI.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_12, N'TP. Hồ Chí Minh', 1);
END

-- Job #013: Business Analyst (Công ty TNHH VTI Education)
DECLARE @CId_13 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH VTI Education');
IF @CId_13 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Business Analyst' AND CompanyID = @CId_13)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Business Analyst', N'MÔ TẢ CÔNG VIỆC:
- Nhận yêu cầu ở mức khái quát từ onsite, tự phân tích và viết thành tài liệu mô tả chức năng phần mềm, tài liệu basic design.
- Tìm hiểu và phân tích các nghiệp vụ sẵn có của khách hàng.
- Communicate trực tiếp với onsiter và khách hàng để thực hiện Q&A, làm rõ yêu cầu, và nhận approve tài liệu.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được hướng dẫn bởi các Mentor giàu kinh nghiệm.
- Cấp giấy chứng nhận thực tập từ Tập đoàn VTI.
- Trải nghiệm môi trường làm việc tại doanh nghiệp.
- Thời gian làm việc: 8h30 - 17h30 – Thứ Hai đến Thứ Sáu.', N'YÊU CẦU ỨNG VIÊN:
- Là sinh viên năm 3, 4 thuộc chuyên ngành CNTT, Kinh tế, Hệ thống quản lí thông tin,...
- Có nền tảng về IT, đã được học hoặc chủ động tìm hiểu các công việc liên quan đến phân tích nghiệp vụ.
- Có kỹ năng viết tài liệu.
- Có khả năng giao tiếp tốt, linh hoạt trong công việc, thông minh và nhanh nhẹn.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_13, N'Đà Nẵng, TP.HCM', 1);
END

-- Job #014: Data Analyst (Công ty TNHH VTI Education)
DECLARE @CId_14 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH VTI Education');
IF @CId_14 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Data Analyst' AND CompanyID = @CId_14)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Data Analyst', N'MÔ TẢ CÔNG VIỆC:
- Được tham gia trực tiếp vào dự án kinh doanh thực tế (Project-Based Learning) ngay từ ngày đầu tiên.
- Được đào tạo chuyên sâu về Excel, Power BI và Ứng dụng AI trong phân tích.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được hướng dẫn bởi các Mentor giàu kinh nghiệm.
- Cấp giấy chứng nhận thực tập từ Tập đoàn VTI.
- Trải nghiệm môi trường làm việc tại doanh nghiệp.
- Thời gian làm việc: 8h30 - 17h30 – Thứ Hai đến Thứ Sáu.', N'YÊU CẦU ỨNG VIÊN:
- Là sinh viên năm 3, năm cuối hoặc mới tốt nghiệp các ngành Kinh tế, Công nghệ thông tin hoặc các ngành liên quan.
- Có kiến thức cơ bản về Excel, SQL, Python và công cụ trực quan như Power BI, Tableau,...
- Tư duy Logic, khả năng làm việc với dữ liệu.
- Tư duy Kinh doanh: Khả năng liên kết số liệu với các quyết định/chiến lược của doanh nghiệp.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_14, N'Đà Nẵng, TP.HCM', 1);
END

-- Job #015: Business Analyst (Công ty Cổ phần R2S)
DECLARE @CId_15 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần R2S');
IF @CId_15 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Business Analyst' AND CompanyID = @CId_15)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Business Analyst', N'MÔ TẢ CÔNG VIỆC:
- Thực hành các nghiệp vụ phân tích yêu cầu phần mềm trong dự án thực tế.
- Mô hình hóa quy trình nghiệp vụ bằng sơ đồ và các tài liệu đặc tả.
- Sử dụng các công cụ hỗ trợ thiết kế UI/UX cơ bản và quản lý dự án.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Trải nghiệm thực tế: Trực tiếp tham gia vào các dự án phần mềm lớn, học hỏi các công nghệ/framework phổ biến nhất hiện nay.
- Cố vấn chuyên môn: Làm việc cùng các chuyên gia giỏi, giàu kinh nghiệm trong lĩnh vực IT.
- Cơ hội nghề nghiệp: Có cơ hội trở thành nhân viên chính thức tại R2S hoặc được giới thiệu sang các đối tác phần mềm lớn của công ty.
- Chứng nhận: Được đánh giá và xác nhận thực tập sau khi kết thúc kỳ thực tập.', N'YÊU CẦU ỨNG VIÊN:
- Biết cách mô hình hóa quy trình bằng các loại sơ đồ nghiệp vụ.
- Sử dụng được các công cụ hỗ trợ BA như: Balsamiq, Figma, Jira.
- Có kiến thức cơ bản về UX/UI và khả năng giao tiếp tốt để trao đổi yêu cầu.
- Đối tượng: Sinh viên đã hoặc sắp tốt nghiệp chuyên ngành CNTT, Toán tin, Khoa học máy tính, Kỹ thuật phần mềm... hoặc liên quan.
- Thời gian: Có thể làm việc Full-time từ Thứ 2 - Thứ 6 (hỗ trợ linh động nếu còn vướng lịch học).
- Thái độ: Ham học hỏi, nhiệt huyết, sẵn sàng đối đầu thử thách và có trách nhiệm với công việc.
- Ngoại ngữ: Ưu tiên ứng viên có khả năng đọc hiểu tài liệu tiếng Anh tốt.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_15, N'TP. Hồ Chí Minh', 1);
END

-- Job #016: Cybersecurity Engineer (Công ty Cổ phần Tập đoàn C.T)
DECLARE @CId_16 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tập đoàn C.T');
IF @CId_16 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Cybersecurity Engineer' AND CompanyID = @CId_16)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Cybersecurity Engineer', N'MÔ TẢ CÔNG VIỆC:
- Kiến trúc và Kỹ thuật bảo mật:
- Thiết kế, triển khai và quản lý các biện pháp bảo vệ dữ liệu, hệ thống mạng.
- Vận hành, tối ưu các hệ thống bảo mật cốt lõi: Firewall, IDS/IPS, EDR, SIEM và VPN.
- Phối hợp với nhóm IT và DevOps triển khai theo nguyên tắc bảo mật ngay từ đầu.
- Triển khai tiêu chuẩn hardening trên môi trường Windows, Linux và Cloud.
- Vận hành an ninh và Ứng phó sự cố:
- Giám sát hệ thống, phát hiện sớm các hành vi bất thường và mối đe dọa.
- Tham gia xử lý sự cố an ninh: điều tra, cô lập, khắc phục và phân tích nguyên nhân gốc rễ.
- Quản lý lỗ hổng và Tuân thủ:
- Đánh giá lỗ hổng định kỳ bằng công cụ quét chuẩn ngành, theo dõi khắc phục.
- Phân tích kết quả kiểm thử xâm nhập nội bộ hoặc bên thứ ba.
- Tham gia xây dựng và đánh giá chính sách, quy trình an toàn thông tin.', N'YÊU CẦU ỨNG VIÊN:
- Có khả năng áp dụng các khái niệm bảo mật trên hạ tầng mạng, hệ điều hành (Linux/Windows) và Cloud.
- Hiểu biết sâu về giao thức mạng (TCP/IP, DNS) và thiết bị bảo mật (Firewall, IDPS, VPN).
- Có kinh nghiệm quét lỗ hổng, kiểm thử xâm nhập và phân tích kết quả.
- Chuyên môn trong vận hành SIEM, EDR và phân tích log bảo mật.
- Nắm vững kiến thức bảo mật và hardening hệ thống.
- Có kinh nghiệm sử dụng scripting (Python, Bash...).
- Có các chứng chỉ: CISSP, CISM, CCSP, OSCP, AWS/Azure Security...
- Kinh nghiệm với SOAR, Kubernetes, Threat Intelligence (MITRE ATT&CK).
- Nền tảng kỹ thuật chuyên sâu về khoa học máy tính, tính cẩn trọng và kỹ năng giải quyết vấn đề tốt.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_16, N'TP. Hồ Chí Minh', 1);
END

-- Job #017: Lead Data Engineer (Công ty Cổ phần Tập đoàn C.T)
DECLARE @CId_17 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tập đoàn C.T');
IF @CId_17 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Lead Data Engineer' AND CompanyID = @CId_17)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Lead Data Engineer', N'MÔ TẢ CÔNG VIỆC:
- Chiến lược Dữ liệu: Xây dựng lộ trình Data Engineering (OKRs/KPIs). Chịu trách nhiệm về kiến trúc dữ liệu và rủi ro kỹ thuật.
- Thiết kế Kiến trúc: Dẫn dắt thiết kế và triển khai kiến trúc Data Lakehouse trên Azure (Data Lake Gen2, Delta Lake, Synapse, Databricks). Tối ưu hóa lưu trữ và truy vấn.
- Phát triển Pipeline: Thiết kế, tối ưu pipeline ETL/ELT hiệu năng cao phục vụ cả batch processing và streaming.', N'Tốt nghiệp chuyên ngành CNTT hoặc tương đương.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_17, N'TP. Hồ Chí Minh', 1);
END

-- Job #018: Data Engineer (Công ty Cổ phần Tập đoàn C.T)
DECLARE @CId_18 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tập đoàn C.T');
IF @CId_18 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Data Engineer' AND CompanyID = @CId_18)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Data Engineer', N'MÔ TẢ CÔNG VIỆC:
- Triển khai Nền tảng: Tham gia thiết kế và triển khai kiến trúc Data Lakehouse trên Azure.
- Phát triển Pipeline: Thiết kế, phát triển, tối ưu các pipeline ETL/ELT hiệu năng cao, tự phục hồi từ nhiều nguồn (on-premise, cloud, streaming, API).
- Hỗ trợ AI & BI: Xây dựng pipeline realtime/near-realtime phục vụ phân tích nâng cao và tích hợp trực tiếp dữ liệu cho các mô hình Machine Learning. Đóng vai trò cầu nối với nhóm AI/BI/DevOps.
- Chiến lược & Kiến trúc: Đề xuất, tham mưu cho Ban Lãnh đạo chiến lược phát triển hạ tầng công nghệ cốt lõi (ổn định, an toàn, sẵn sàng mở rộng).
- Tư vấn & Triển khai: Thiết kế mô hình chuẩn có thể tái sử dụng cho Tập đoàn và các công ty thành viên. Cung cấp môi trường triển khai tự động hóa cao (DevOps, Kubernetes, Cloud).
- Vận hành (Shared Services): Đóng vai trò đầu mối (contact point) hỗ trợ người dùng End-to-End. Ứng dụng công nghệ nền tảng để thúc đẩy chuyển đổi số.
- Quản lý nhân sự: Phân công, giám sát, đánh giá hiệu suất và đào tạo đội ngũ nhân viên trong Phòng.
- Kiến trúc Nền tảng: Thiết kế kiến trúc và xây dựng Internal Developer Platform (IDP). Định hướng chiến lược hạ tầng Cloud/Hybrid. Thiết kế hệ thống HA, Auto Scaling, DR.
- DevOps & Tự động hóa: Vận hành Kubernetes cluster production quy mô lớn. Chuẩn hóa CI/CD, GitOps. Áp dụng Infrastructure as Code (Terraform/Ansible).
- Observability & Security: Xây dựng hệ thống giám sát (Prometheus, Grafana, ELK, Jaeger) và tiêu chuẩn bảo mật (IAM, RBAC, Container security).
- Leadership: Đóng vai trò Technical Leader, tư vấn kiến trúc trực tiếp cho EM/CTO và mentoring đội ngũ.
- Xây dựng Nền tảng: Vận hành Internal Platform phục vụ DevOps. Quản lý hạ tầng Cloud (AWS/Azure/GCP) bằng Terraform/Ansible.
- Container & CI/CD: Vận hành Kubernetes cluster. Triển khai và tối ưu CI/CD pipeline (Jenkins, GitLab CI). Chuẩn hóa quy trình release.
- Giám sát hệ thống: Xây dựng hệ thống Observability (Prometheus, Grafana, ELK).
- Hỗ trợ: Hỗ trợ team Dev cải thiện hiệu năng, bảo mật và chuẩn hóa quy trình DevOps.
- Thiết kế & Quản trị: Thiết kế, triển khai hạ tầng On-premise/Hybrid/Cloud. Quản trị Windows/Linux Server, ảo hóa (VMware/Hyper-V) và lưu trữ (SAN/NAS).
- Mạng & Bảo mật: Quản lý hạ tầng mạng (Core/Access), Firewall, VPN. Thiết kế giải pháp Backup/DR, BCP và High Availability (HA).
- Vận hành bậc cao: Tự động hóa hệ thống bằng PowerShell/Bash/Python. Xử lý sự cố nghiêm trọng (L2/L3).
- Đào tạo & Quy trình: Xây dựng SOP, tài liệu kiến trúc và mentoring cho team Junior/Middle.
- Đảm bảo SLA: Quản lý vận hành hạ tầng IT (Server, Network, Storage, Cloud) đảm bảo SLA ≥ 99.9%. Giám sát 24/7, xử lý sự cố khẩn cấp (RCA).
- Quản trị hạ tầng: Vận hành ảo hóa (VMware/Hyper-V), Cloud (AWS/Azure/GCP). Quản trị Firewall, VPN, Load Balancer. Thực hiện Backup định kỳ.
- Quy trình chuẩn: Xây dựng SOP, tiêu chuẩn ITIL (Change/Incident/Problem management). Phối hợp team Dev release hệ thống.
- Đào tạo: Mentoring đội ngũ vận hành cấp dưới.
- Giám sát và đảm bảo hệ thống Server, Network, Storage hoạt động ổn định.
- Quản trị Windows Server (AD, DNS, DHCP, File Server), Linux Server và môi trường ảo hóa.
- Cấu hình và hỗ trợ vận hành thiết bị mạng (Switch, Router, Firewall). Thực hiện Backup/Restore (Veeam).
- Xử lý sự cố hệ thống mức độ L1/L2. Cập nhật tài liệu kỹ thuật, SOP.
- Giám sát tình trạng hoạt động hàng ngày của Server, Network, Storage và dịch vụ CNTT.
- Hỗ trợ quản trị môi trường ảo hóa (VMware/Hyper-V) và Windows/Linux Server cơ bản.
- Quản lý cấu hình mạng cơ bản. Theo dõi monitoring (Zabbix, Prometheus).
- Tiếp nhận và xử lý lỗi L1/L2. Thực hiện Backup/Restore dữ liệu.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Đại học/Thạc sĩ chuyên ngành CNTT, Khoa học Dữ liệu, HTTT.
- Tối thiểu 5 năm kinh nghiệm phát triển các giải pháp dữ liệu end-to-end trên môi trường production.
- Kinh nghiệm thực chiến với Azure Cloud (Data Lake Storage Gen2, Synapse, Data Factory, Databricks).
- Thành thạo SQL và Python hoặc PySpark. Hiểu biết vững chắc về kiến trúc Lakehouse
- PHÒNG HẠ TẦNG VÀ NỀN TẢNG
- TRƯỞNG PHÒNG HẠ TẦNG VÀ NỀN TẢNG
- Độ tuổi: Từ 30 tuổi trở lên. Tốt nghiệp Đại học trở lên chuyên ngành CNTT, Khoa học Máy tính, Kỹ thuật Phần mềm...
- Kinh nghiệm: Tối thiểu 03 năm kinh nghiệm tương đương trong lĩnh vực Hạ tầng, Phát triển ứng dụng & Nền tảng.
- Năng lực: Có kỹ năng quản trị hệ thống mạng hạ tầng phức tạp và hệ thống thông tin với quy mô lên đến 1000 users. Kỹ năng tổ chức, điều hành công việc xuất sắc.
- Ưu tiên: Sở hữu các chứng chỉ chuyên ngành về Quản trị Hệ thống, Mạng hạ tầng cơ sở.
- SENIOR PLATFORM ENGINEER (KỸ SƯ NỀN TẢNG CẤP CAO)
- Tối thiểu 5–8 năm kinh nghiệm DevOps/Cloud/Platform Engineering. Ít nhất 3 năm vận hành hệ thống production quy mô lớn.
- Thành thạo Linux, Kubernetes, IaC (bắt buộc vững Terraform).
- Có kinh nghiệm Cloud (AWS/Azure/GCP). Khả năng scripting tốt (Bash, Python; biết Go là lợi thế).
- Ưu tiên: Chứng chỉ CKA/CKS, AWS/Azure Architect; Từng xây dựng IDP.
- PLATFORM ENGINEER
- Tối thiểu 3–5 năm kinh nghiệm DevOps/Cloud/Platform Engineering, từng vận hành hệ thống production.
- Thành thạo Linux, IaC (bắt buộc Terraform).
- Có kinh nghiệm vận hành Kubernetes production, CI/CD, GitOps.
- Hiểu về networking, load balancing, reverse proxy. Biết scripting (Bash, Python).
- SENIOR KỸ SƯ HỆ THỐNG CNTT (SENIOR IT SYSTEM ENGINEER)
- Tối thiểu 5 năm kinh nghiệm quản trị hệ thống (trong đó ≥ 2 năm làm Senior/Leader). Đã triển khai hệ thống ≥ 200 users hoặc multi-site.
- Thành thạo Windows/Linux, ảo hóa. Hiểu sâu Networking (VLAN, Routing, OSPF, Firewall).
- Có kinh nghiệm triển khai Backup (Veeam) và kiểm thử DR Site.
- SENIOR VẬN HÀNH HỆ THỐNG (SENIOR IT OPERATIONS ENGINEER)
- Tối thiểu 5 năm kinh nghiệm IT Operations/System Engineer. Từng vận hành hệ thống production ≥ 200 users.
- Thành thạo Windows/Linux Server, ảo hóa, HA, Networking vững (VLAN, Firewall, VPN).
- Có khả năng scripting (PowerShell/Bash) để tự động hóa. Hiểu quy trình ITIL. Chịu được áp lực xử lý sự cố khẩn cấp.
- Tốt nghiệp Cao đẳng/Đại học chuyên ngành CNTT, Mạng máy tính.
- năm kinh nghiệm vận hành hệ thống (System Admin/IT Support).
- Hiểu biết Windows/Linux cơ bản, mạng TCP/IP, VLAN, Routing. Biết Scripting là một điểm cộng.
- Tốt nghiệp Cao đẳng/Đại học chuyên ngành CNTT, Mạng máy tính.
- năm kinh nghiệm IT Support/System Admin.
- Hiểu cơ bản hệ điều hành máy chủ và mạng lưới. Cẩn thận, trách nhiệm và có khả năng đọc hiểu tài liệu tiếng Anh.', N'20 - 35 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_18, N'TP. Hồ Chí Minh', 1);
END

-- Job #019: Fullstack Developer (Công ty Cổ phần Tập đoàn C.T)
DECLARE @CId_19 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tập đoàn C.T');
IF @CId_19 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Fullstack Developer' AND CompanyID = @CId_19)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Fullstack Developer', N'MÔ TẢ CÔNG VIỆC:
- Phát triển, tùy chỉnh và mở rộng các chức năng (module) cho hệ thống HRM/ERP nội bộ.
- Hiện thực hóa quy trình nghiệp vụ trên hệ thống; tích hợp hệ thống nội bộ với các dịch vụ bên ngoài.
- Tham gia xử lý lỗi, tối ưu hiệu năng backend và hỗ trợ phát triển giao diện (form, dashboard, cấu hình hiển thị).
- Phối hợp cùng BA/HR/PM triển khai và cải tiến các quy trình vận hành.', N'YÊU CẦU ỨNG VIÊN:
- Có 3–5 năm kinh nghiệm phát triển phần mềm (thiên về Backend/ERP).
- Backend: Thành thạo Python (ưu tiên) hoặc ngôn ngữ tương đương. Hiểu và phát triển tốt RESTful API. Kinh nghiệm làm việc với CSDL quan hệ (PostgreSQL/MySQL).
- Hệ thống: Có kinh nghiệm customize framework/nền tảng open-source (Frappe, Odoo). Hiểu kiến trúc ứng dụng doanh nghiệp (multi-module, workflow), caching, background job.
- Frontend: Nắm cơ bản framework Frontend (React/Vue). Thành thạo HTML, CSS, JavaScript; có khả năng chỉnh sửa form, layout và gọi API.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_19, N'TP. Hồ Chí Minh', 1);
END

-- Job #020: Business Analyst (Công ty Cổ phần Tập đoàn C.T)
DECLARE @CId_20 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tập đoàn C.T');
IF @CId_20 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Business Analyst' AND CompanyID = @CId_20)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Business Analyst', N'MÔ TẢ CÔNG VIỆC:
- Phân tích & Chuẩn hóa: Thu thập, làm rõ yêu cầu nghiệp vụ. Tối ưu hóa quy trình cho hệ thống ERP nội bộ và GASCO Platform.
- Tài liệu hóa: Xây dựng và quản lý tài liệu nghiệp vụ (BRD, FRD, Use Case, User Story, Process Flow, Data Flow).
- Kết nối & Triển khai: Làm cầu nối giữa các phòng ban nghiệp vụ và đội kỹ thuật. Tham gia thiết kế giải pháp, phối hợp kiểm thử và nghiệm thu (UAT).
- Tích hợp: Đảm bảo tính nhất quán dữ liệu và luồng nghiệp vụ giữa ERP, Platform và các hệ thống tích hợp (CRM, OMS, TMS).
- Chiến lược & Framework: Phân tích yêu cầu, xác định phạm vi và xây dựng Automation Test Strategy. Thiết kế, phát triển Automation Framework cho UI (Selenium/Cypress/Playwright) và API testing (REST Assured/Postman).
- CI/CD: Tích hợp automation test vào CI/CD pipeline. Phối hợp với DevOps để tối ưu thời gian chạy test và tăng độ tin cậy.
- Thực thi & Quản lý lỗi: Thực hiện manual/exploratory testing cho các nghiệp vụ phức tạp. Phát hiện, phân loại, theo dõi lỗi và phối hợp phân tích root cause.
- Cải tiến & Mentoring: Đề xuất cải tiến QA process. Hướng dẫn và mentoring cho Junior/Mid QA về tư duy và kỹ thuật automation.
- Khung Quản trị: Xây dựng, triển khai và vận hành khung IT Governance phù hợp với chiến lược doanh nghiệp. Thiết lập chính sách, tiêu chuẩn.
- Kiểm soát & Tuân thủ: Xây dựng hệ thống kiểm soát nội bộ IT. Theo dõi tuân thủ quy định nội bộ/pháp lý và phối hợp thực hiện kiểm toán định kỳ.
- Quản trị Rủi ro: Đánh giá, nhận diện rủi ro công nghệ. Theo dõi chỉ số rủi ro và đề xuất biện pháp phòng ngừa.
- Đo lường Hiệu quả: Xây dựng KPI, thiết lập dashboard báo cáo quản trị và theo dõi hiệu suất dịch vụ, dự án CNTT.
- Đề xuất và tham mưu cho Giám đốc Ban DAIT/Ban Lãnh đạo Tập đoàn các chiến lược, chính sách về an toàn thông tin.
- Tư vấn, thiết kế, triển khai và duy trì kiến trúc an ninh thông tin tổng thể cho Tập đoàn và các đơn vị thành viên.
- Thiết kế kiến trúc an ninh cho hạ tầng, nền tảng, ứng dụng, dữ liệu và cloud, đảm bảo an ninh được tích hợp ngay từ thiết kế (Security by design).
- Quản trị và Vận hành:
- Xây dựng đội ngũ giám sát an ninh (SOC) tập trung và phản ứng nhanh với sự cố an ninh thông tin.
- Ứng dụng Threat Intelligence và AI để phát hiện sớm các cuộc tấn công.
- Xây dựng đội ngũ kiểm thử an ninh: dò quét, kiểm thử và vá lỗ hổng bảo mật định kỳ.
- Quản trị rủi ro, tuân thủ và chính sách an ninh.
- Nâng cao nhận thức và văn hóa an ninh thông tin cho người dùng.
- Công tác tác nghiệp:
- Nghiên cứu xây dựng cơ chế, chính sách (quy chế, quy định, quy trình) trong hoạt động quản lý an toàn thông tin.
- Thực hiện rà soát hệ thống cơ sở hạ tầng vật lý, CNTT, các hoạt động sản xuất kinh doanh nhằm phân tích rủi ro trên toàn hệ thống.', N'YÊU CẦU ỨNG VIÊN:
- Tối thiểu 6–9 năm kinh nghiệm làm BA cho hệ thống ERP nội bộ hoặc các phần mềm quản trị và vận hành nội bộ.
- Hiểu rõ các nghiệp vụ: Tài chính – kế toán; Bán hàng, mua sắm, hợp đồng; Quản lý chi phí, tài sản, nguồn lực.
- Có kinh nghiệm làm BA cho các hệ thống: Marketplace, Booking system, Asset/Resource sharing platform.
- Hiểu rõ mô hình đa đối tác và có khả năng phân tích luồng dữ liệu, phối hợp triển khai tích hợp API.
- Tối thiểu 5–7 năm kinh nghiệm trong lĩnh vực QC/QA, trong đó có ít nhất 3–4 năm kinh nghiệm chuyên sâu về Automation Testing.
- Có kinh nghiệm xây dựng framework từ đầu hoặc tái cấu trúc. Quen thuộc với môi trường Agile/Scrum, CI/CD & DevOps.
- Thành thạo ít nhất một ngôn ngữ: Java, JavaScript/TypeScript, Python. Hiểu rõ OOP và Clean code.
- Ưu tiên có kinh nghiệm về Performance testing (JMeter, k6) và Security testing.
- Tốt nghiệp Đại học chuyên ngành: CNTT, Hệ thống thông tin, Quản trị CNTT hoặc liên quan.
- Tối thiểu 3–5 năm kinh nghiệm trong lĩnh vực CNTT hoặc quản trị CNTT.
- Có kinh nghiệm thực tiễn về IT Governance, IT Compliance, hoặc IT Risk.
- Hiểu biết sâu về IT Governance Framework, Quản trị rủi ro CNTT, Kiểm soát nội bộ IT và có kỹ năng phân tích xuất sắc.
- PHÒNG SECURITY
- TRƯỞNG PHÒNG AN NINH THÔNG TIN
- Có ít nhất 03 năm kinh nghiệm ở vị trí tương đương tại các Công ty, tập đoàn lớn.
- Có kiến thức/kinh nghiệm chuyên sâu trong việc xây dựng, phát triển, vận hành, quản trị hệ thống An ninh thông tin.
- Có các chứng chỉ quốc tế về An ninh thông tin như: CISSP, OSCP, CISA, ISO27001...
- Có kinh nghiệm trực tiếp tham gia xử lý các sự cố về An toàn thông tin.
- Khả năng giao tiếp và đọc hiểu tài liệu tiếng Anh chuyên ngành tốt.
- Kỹ năng hoạch định, tổ chức điều hành công việc, thuyết phục và đào tạo nhân viên.', N'20 - 35 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_20, N'TP. Hồ Chí Minh', 1);
END

-- Job #021: Backend Developer (Công ty Cổ phần Tập đoàn C.T)
DECLARE @CId_21 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tập đoàn C.T');
IF @CId_21 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Backend Developer' AND CompanyID = @CId_21)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Backend Developer', N'MÔ TẢ CÔNG VIỆC:
- Phát triển và bảo trì các dịch vụ backend theo kiến trúc API-based.
- Thiết kế, tối ưu cấu trúc cơ sở dữ liệu để đảm bảo hiệu năng và tính toàn vẹn.
- Tham gia tích hợp với các hệ thống bên ngoài thông qua API/Webhook.
- Xử lý lỗi, tối ưu hiệu năng, đảm bảo code sạch, dễ bảo trì và tuân thủ chuẩn coding.', N'YÊU CẦU ỨNG VIÊN:
- Có 3–5 năm kinh nghiệm phát triển Backend (ưu tiên ứng viên từng làm hệ thống CRM, ERP, SaaS).
- Thành thạo ít nhất một ngôn ngữ: NodeJS / Python / Java / PHP.
- Xây dựng và tối ưu tốt RESTful API; nắm vững phân quyền (authentication, authorization), xử lý transaction.
- Kinh nghiệm sâu với CSDL quan hệ (PostgreSQL/MySQL).
- Hiểu biết về kiến trúc client-server, caching, queue, background processing. Khả năng làm việc độc lập ở mức module.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_21, N'TP. Hồ Chí Minh', 1);
END

-- Job #022: Frontend Developer (Công ty Cổ phần Tập đoàn C.T)
DECLARE @CId_22 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tập đoàn C.T');
IF @CId_22 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Frontend Developer' AND CompanyID = @CId_22)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Frontend Developer', N'MÔ TẢ CÔNG VIỆC:
- Phát triển và duy trì giao diện người dùng (UI/UX) cho ứng dụng Web/Mobile theo thiết kế.
- Tích hợp và xử lý dữ liệu từ backend thông qua API. Xử lý dữ liệu bất đồng bộ.
- Tối ưu hiệu năng hiển thị, đảm bảo giao diện responsive tương thích đa thiết bị.
- Tổ chức cấu trúc code rõ ràng, dễ bảo trì, dễ mở rộng. Chủ động xử lý bug và cải tiến giao diện.
- Chiến lược & Tham mưu: Đề xuất và tham mưu cho Giám đốc Ban DAIT/Ban Lãnh đạo các chiến lược, chính sách nhằm đảm bảo tuân thủ quy định và tiêu chuẩn.
- IT Governance: Xây dựng và duy trì mô hình quản trị CNTT, Data & AI cùng các quy trình tiêu chuẩn. Đảm bảo các hoạt động công nghệ phù hợp chiến lược doanh nghiệp, kiểm soát rủi ro tốt.
- Quản trị Dự án (PMO): Quản lý danh mục chương trình, dự án CNTT – Data – AI. Thiết lập và giám sát tiến độ, phạm vi, nguồn lực và rủi ro.
- Phân tích Nghiệp vụ (BA) & Kiểm soát (QA/QC): Thu thập, chuẩn hóa yêu cầu nghiệp vụ. Kiểm soát thay đổi yêu cầu và giám sát tuân thủ chất lượng quy trình (ISO 27001, ITIL, COBIT,...).
- Quản trị & Theo dõi Dự án: Theo dõi danh mục các dự án CNTT – Data – AI. Cập nhật, giám sát tiến độ, phạm vi, nguồn lực và rủi ro. Chuẩn hóa tài liệu quản trị (Project Charter, Plan, Report...).
- Phân tích Nghiệp vụ (BA): Phối hợp thu thập, phân tích, làm rõ và chuẩn hóa yêu cầu từ các đơn vị.
- Kiểm soát Chất lượng (QA/QC): Theo dõi việc tuân thủ quy trình quản lý dự án, quy trình phát triển và các chính sách nội bộ. Phát hiện sớm rủi ro về tiến độ và chất lượng.
- Tuân thủ CNTT: Giám sát tuân thủ tiêu chuẩn CNTT. Là đầu mối tổng hợp thông tin phục vụ kiểm toán nội bộ và báo cáo quản trị.', N'YÊU CẦU ỨNG VIÊN:
- Có 3–5 năm kinh nghiệm phát triển Frontend (ưu tiên làm hệ thống nghiệp vụ như CRM, E-commerce, ERP, SaaS).
- Thành thạo một trong các framework: React / Vue / Angular / React Native.
- Nắm vững HTML, CSS, JavaScript/TypeScript.
- Hiểu kiến trúc component-based, quản lý state (State management).
- Hiểu rõ luồng dữ liệu (Giao diện -> API -> Backend) và cơ chế xác thực (token-based auth). Tư duy tối ưu trải nghiệm người dùng tốt.
- PHÒNG QUẢN TRỊ VÀ TUÂN THỦ
- TRƯỞNG PHÒNG QUẢN TRỊ DỰ ÁN VÀ TUÂN THỦ
- Có ít nhất 03 năm kinh nghiệm ở vị trí tương đương trong lĩnh vực Tuân thủ CNTT hoặc Kiểm toán CNTT.
- Có kiến thức chuyên sâu về GRC (Quản trị, Rủi ro và Tuân thủ).
- Hiểu biết vững về các tiêu chuẩn quốc tế về CNTT (PCI DSS, ISO 27000, ITIL, NIST...).
- Kỹ năng hoạch định, tổ chức điều hành công việc, thuyết phục và lãnh đạo đội ngũ xuất sắc. Đọc hiểu tài liệu Tiếng Anh chuyên ngành tốt.
- Độ tuổi: Từ 30 tuổi trở lên. Tốt nghiệp Đại học trở lên chuyên ngành CNTT, Hệ thống thông tin, Quản trị dự án, Quản trị rủi ro...
- Tối thiểu 02–03 năm kinh nghiệm tham gia quản lý hoặc hỗ trợ quản lý dự án CNTT. (Ưu tiên ứng viên có kinh nghiệm PMO, QA/QC, Tuân thủ CNTT / Kiểm toán CNTT).
- Hiểu biết cơ bản về PMO, GRC. Có kiến thức về các tiêu chuẩn ISO 27001, ITIL, COBIT, NIST CSF là một lợi thế.
- Kỹ năng tổng hợp, phân tích báo cáo và tiếng Anh chuyên ngành tốt.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_22, N'TP. Hồ Chí Minh', 1);
END

-- Job #023: Network Engineer (Công ty Cổ phần Tập đoàn C.T)
DECLARE @CId_23 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tập đoàn C.T');
IF @CId_23 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Network Engineer' AND CompanyID = @CId_23)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Network Engineer', N'MÔ TẢ CÔNG VIỆC:
- Thiết kế, triển khai và vận hành hệ thống mạng LAN/WAN/WiFi doanh nghiệp.
- Cấu hình và quản trị Switch, Router, Firewall (Cisco, Fortinet, Juniper...).
- Xây dựng VPN (Site-to-Site, Remote Access). Cấu hình VLAN, STP, Routing (Static, OSPF), NAT, ACL.
- Giám sát hiệu suất mạng, tối ưu băng thông và xử lý sự cố (L1/L2). Viết tài liệu IP Plan, sơ đồ mạng.
- Tiếp nhận và xử lý yêu cầu CNTT (L1) qua hệ thống ticket, điện thoại, trực tiếp.
- Cài đặt phần mềm, cấu hình máy tính (Windows/macOS) và thiết bị văn phòng.
- Quản lý tài khoản AD (tạo/sửa quyền). Hỗ trợ cấu hình Email, kết nối LAN/WiFi, VPN.
- Phối hợp L2/L3 xử lý sự cố phức tạp. Hướng dẫn người dùng tuân thủ bảo mật nội bộ.
- Chiến lược & Tham mưu: Tham mưu cho Giám đốc Ban DAIT/Ban Lãnh đạo về chiến lược phát triển, nâng cấp các ứng dụng số phục vụ vận hành nội bộ và khách hàng.
- Quản trị phát triển: Lập kế hoạch, tổ chức phát triển và định hướng thiết kế, lựa chọn công nghệ cho các ứng dụng (hướng tới tự động hóa quy trình, tối ưu chi phí và nâng cao trải nghiệm).
- Kiểm soát chất lượng: Kiểm soát chất lượng lập trình, chuẩn hóa quy trình phát triển phần mềm và đảm bảo an toàn, tuân thủ bảo mật.
- Hợp tác & Điều phối: Làm việc với các đối tác nội bộ, đối tác nước ngoài và các bộ phận chuyên môn để làm rõ yêu cầu nghiệp vụ, giải pháp kỹ thuật.
- Quản lý hệ thống: Chỉ đạo nghiệp vụ, hướng dẫn chuyên môn cho các đầu mối IT tại các đơn vị thành viên trực thuộc Tập đoàn.
- Phát triển sản phẩm: Phối hợp phân tích yêu cầu kinh doanh, hành vi người dùng. Điều phối phát triển các sản phẩm/ứng dụng hướng khách hàng (App, Web, Portal, hệ thống tích hợp).
- Thiết kế & Trải nghiệm: Tham gia thiết kế trải nghiệm người dùng (UX/UI), xây dựng luồng chức năng và kiến trúc giải pháp.
- Kiểm soát & Tối ưu: Giám sát chất lượng sản phẩm (tính ổn định, hiệu năng, bảo mật). Theo dõi vận hành sau triển khai, thu thập phản hồi và cải tiến.
- Điều phối & Quản lý: Phân công, giám sát đội ngũ. Làm việc chặt chẽ với các đơn vị Kinh doanh, Marketing và đối tác công nghệ.
- Phân tích yêu cầu: Khảo sát nhu cầu nghiệp vụ nội bộ và chuyển hóa thành yêu cầu kỹ thuật.
- Triển khai & Vận hành: Điều phối phát triển, nâng cấp và vận hành các hệ thống ERP, ITSM, HRM, OMS, báo cáo quản trị...
- Kiểm soát chất lượng: Trực tiếp giám sát chất lượng phát triển phần mềm, quy trình kiểm thử và đưa vào triển khai thực tế.
- Hỗ trợ & Đào tạo: Hướng dẫn, hỗ trợ kỹ thuật cho người dùng và đầu mối IT các đơn vị. Chuẩn hóa quy trình, tài liệu kỹ thuật.
- Quản lý đội ngũ: Phân công, theo dõi hiệu suất nhân sự. Đảm bảo tuân thủ chặt chẽ các quy định về an toàn thông tin.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Cao đẳng/Đại học chuyên ngành CNTT. Tối thiểu 2–3 năm kinh nghiệm Network Engineer.
- Hiểu sâu OSI, TCP/IP, Routing, VLAN. Kinh nghiệm cấu hình Switch L2/L3, Firewall, IPS/IDS.
- Kiến thức mạng không dây (802.11). Ưu tiên có chứng chỉ CCNA/CCNP, NSE4...
- Tốt nghiệp Trung cấp trở lên chuyên ngành CNTT. 0–2 năm kinh nghiệm (Chấp nhận Fresher có đào tạo).
- Nắm vững phần cứng, Windows/macOS và mạng LAN cơ bản.
- Kỹ năng giao tiếp tốt, kiên nhẫn, thân thiện và hỗ trợ người dùng nhiệt tình.
- PHÒNG PHÁT TRIỂN ỨNG DỤNG
- TRƯỞNG PHÒNG PHÁT TRIỂN ỨNG DỤNG
- Độ tuổi: Từ 30 tuổi trở lên. Tốt nghiệp Đại học trở lên chuyên ngành CNTT, Kỹ thuật phần mềm, AI, Điện tử Viễn thông...
- Kinh nghiệm: Tối thiểu 03 năm kinh nghiệm quản lý phát triển/vận hành ứng dụng (ưu tiên có kinh nghiệm với hệ thống ERP, ITSM, CRM, TMS hoặc EMS).
- Năng lực chuyên môn: Có kinh nghiệm triển khai dự án theo phương pháp Agile/Scrum. Có kinh nghiệm với phát triển ứng dụng nội bộ/SAP. Nắm vững ngôn ngữ C/C++, Python.
- Kỹ năng mềm: Kỹ năng hoạch định, tổ chức, lãnh đạo, đàm phán và thuyết phục xuất sắc. Đọc hiểu tài liệu Tiếng Anh chuyên ngành tốt.
- PHÓ PHÒNG ỨNG DỤNG KHÁCH HÀNG
- Độ tuổi: Từ 30 tuổi trở lên. Tốt nghiệp Đại học trở lên chuyên ngành CNTT hoặc liên quan.
- Kinh nghiệm: Tối thiểu 03 năm kinh nghiệm phát triển/triển khai ứng dụng hướng khách hàng và sản phẩm số. Có kinh nghiệm làm việc với App/Web, API, hệ thống tích hợp.
- Năng lực: Tư duy sản phẩm nhạy bén, hiểu sâu về UX/UI và mục tiêu kinh doanh. Nắm vững quy trình Agile/Scrum. Sử dụng thành thạo C/C++, Python...
- Kỹ năng mềm: Lãnh đạo, điều hành công việc, giải quyết vấn đề. Tiếng Anh chuyên ngành tốt.
- PHÓ PHÒNG ỨNG DỤNG NỘI BỘ
- Độ tuổi: Từ 30 tuổi trở lên. Tốt nghiệp Đại học trở lên chuyên ngành CNTT hoặc liên quan.
- Kinh nghiệm: Tối thiểu 03 năm kinh nghiệm phát triển/triển khai ứng dụng nội bộ. Ưu tiên có kinh nghiệm sâu về ERP, ITSM, CRM, HRM.
- Năng lực: Kinh nghiệm thực chiến Agile/Scrum và phát triển ứng dụng nội bộ/SAP. Thành thạo C/C++, Python...
- Kỹ năng mềm: Quản lý dự án, tổ chức công việc và giao tiếp liên phòng ban xuất sắc.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_23, N'TP. Hồ Chí Minh', 1);
END

-- Job #024: Lead Cybersecurity Engineer (Công ty Cổ phần Tập đoàn C.T)
DECLARE @CId_24 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tập đoàn C.T');
IF @CId_24 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Lead Cybersecurity Engineer' AND CompanyID = @CId_24)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Lead Cybersecurity Engineer', N'MÔ TẢ CÔNG VIỆC:
- Chịu trách nhiệm xây dựng, dẫn dắt chiến lược an ninh mạng và mô hình quản trị bảo mật của tổ chức.
- Đóng vai trò đầu mối kỹ thuật cao nhất xử lý các quyết định bảo mật và sự cố nghiêm trọng.
- Dẫn dắt đội ngũ an ninh mạng, thúc đẩy văn hóa bảo mật liên phòng ban.
- Kiến trúc và Kỹ thuật bảo mật:
- Lập kế hoạch, thiết kế, quản lý các biện pháp bảo vệ dữ liệu, hệ thống và hạ tầng mạng.
- Vận hành và tối ưu các hệ thống bảo mật cốt lõi: Firewall, IDS/IPS, EDR, SIEM, VPN.
- Phối hợp với team IT/DevOps đảm bảo nguyên tắc bảo mật từ khâu thiết kế.', N'YÊU CẦU ỨNG VIÊN:
- Vận hành an ninh và Quản lý rủi ro:
- Giám sát hệ thống, chủ trì điều tra, xử lý sự cố an ninh và phân tích nguyên nhân gốc rễ.
- Đánh giá lỗ hổng định kỳ, ưu tiên khắc phục và phân tích kết quả kiểm thử xâm nhập.
- Có khả năng áp dụng bảo mật trên nhiều lớp: hạ tầng mạng, hệ điều hành (Linux/Windows) và Cloud.
- Am hiểu sâu giao thức mạng (TCP/IP, DNS, Routing) và thiết bị bảo mật (Firewall, IDPS, Load Balancer, VPN).
- Có kinh nghiệm thực hành công cụ quét lỗ hổng, kiểm thử xâm nhập (Pentest).
- Chuyên môn cao trong vận hành SIEM, EDR và phân tích log bảo mật.
- Kinh nghiệm sử dụng scripting (Python, Bash) để tự động hóa.
- Có chứng chỉ: CISSP, CISM, CCSP, OSCP, AWS/Azure Security...
- Kinh nghiệm với nền tảng SOAR, bảo mật Kubernetes (EKS/AKS/GKE).
- Kinh nghiệm phân tích Threat Intelligence (MITRE ATT&CK).
- Tư duy chiến lược, năng lực lãnh đạo và giải quyết vấn đề xuất sắc.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_24, N'TP. Hồ Chí Minh', 1);
END

-- Job #025: Business Analyst (Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín)
DECLARE @CId_25 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín');
IF @CId_25 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Business Analyst' AND CompanyID = @CId_25)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Business Analyst', N'MÔ TẢ CÔNG VIỆC:
- Tham gia hỗ trợ xây dựng, phát triển, triển khai và vận hành các hệ thống công nghệ thông tin của Ngân hàng.
- Hỗ trợ các dự án chuyển đổi số, ngân hàng số, ứng dụng nội bộ và nền tảng dữ liệu theo định hướng của Ngân hàng.
- Phối hợp với các đơn vị nghiệp vụ và đội ngũ chuyên môn để tìm hiểu, tiếp nhận yêu cầu và hỗ trợ triển khai giải pháp công nghệ.
- Tham gia hỗ trợ kiểm thử (testing), vận hành và giám sát hệ thống dưới sự hướng dẫn của cán bộ phụ trách.
- Thực hiện các công việc khác theo phân công nhằm nâng cao kỹ năng và hiểu biết thực tế.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 4 hoặc sắp tốt nghiệp các chuyên ngành: Công nghệ thông tin, Kỹ thuật phần mềm, Hệ thống thông tin, Khoa học máy tính hoặc tương đương.
- Có kiến thức nền tảng hoặc định hướng phát triển trong một trong các lĩnh vực:', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_25, N'TP. Hồ Chí Minh', 1);
END

-- Job #026: Technical Architect (Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín)
DECLARE @CId_26 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín');
IF @CId_26 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Technical Architect' AND CompanyID = @CId_26)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Technical Architect', N'MÔ TẢ CÔNG VIỆC:
- Tham gia hỗ trợ xây dựng, phát triển, triển khai và vận hành các hệ thống công nghệ thông tin của Ngân hàng.
- Hỗ trợ các dự án chuyển đổi số, ngân hàng số, ứng dụng nội bộ và nền tảng dữ liệu theo định hướng của Ngân hàng.
- Phối hợp với các đơn vị nghiệp vụ và đội ngũ chuyên môn để tìm hiểu, tiếp nhận yêu cầu và hỗ trợ triển khai giải pháp công nghệ.
- Tham gia hỗ trợ kiểm thử (testing), vận hành và giám sát hệ thống dưới sự hướng dẫn của cán bộ phụ trách.
- Thực hiện các công việc khác theo phân công nhằm nâng cao kỹ năng và hiểu biết thực tế.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 4 hoặc sắp tốt nghiệp các chuyên ngành: Công nghệ thông tin, Kỹ thuật phần mềm, Hệ thống thông tin, Khoa học máy tính hoặc tương đương.
- Có kiến thức nền tảng hoặc định hướng phát triển trong một trong các lĩnh vực:', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_26, N'TP. Hồ Chí Minh', 1);
END

-- Job #027: Business Analyst (MebiSoft)
DECLARE @CId_27 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'MebiSoft');
IF @CId_27 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Business Analyst' AND CompanyID = @CId_27)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Business Analyst', N'MÔ TẢ CÔNG VIỆC:
- Tiếp nhận yêu cầu: Làm việc trực tiếp với các bộ phận vận hành (Kho, Vận chuyển, Mua hàng) và Product Manager để thu thập, phân tích và làm rõ các yêu cầu nghiệp vụ liên quan đến hệ thống E-commerce và Quản lý kho.
- Tài liệu hóa: Viết và quản lý các tài liệu đặc tả yêu cầu (SRS, URD), vẽ quy trình nghiệp vụ (Flowchart, BPMN), và thiết kế bản mẫu giao diện (Wireframe/Mockup) cho đội ngũ lập trình.
- Cầu nối giao tiếp: Truyền tải yêu cầu nghiệp vụ một cách chính xác cho đội ngũ Developer và Tester; đảm bảo team kỹ thuật hiểu đúng logic vận hành kho và luân chuyển hàng hóa.
- Kiểm thử (UAT): Hỗ trợ người dùng cuối kiểm thử tính năng (UAT) để đảm bảo sản phẩm bàn giao đáp ứng đúng nhu cầu thực tế của bộ phận kho vận và SCM.
- Đào tạo & Hỗ trợ: Soạn thảo hướng dẫn sử dụng và hỗ trợ người dùng trong quá trình vận hành.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được hỗ trợ xác nhận thực tập và đóng dấu báo cáo.
- Môi trường năng động, cởi mở. Có lộ trình thăng tiến rõ ràng.
- Cơ hội phát triển kỹ năng Digital Marketing, Branding và Content Strategy.
- Lương/thưởng: Thỏa thuận theo năng lực.', N'YÊU CẦU ỨNG VIÊN:
- Kiến thức nền tảng hoặc kinh nghiệm bước đầu về E-commerce (đặt hàng, xử lý đơn hàng). Có kiến thức cơ bản về SCM (Supply Chain Management) hoặc WMS (Warehouse Management System - Nhập, Xuất, Tồn, Kiểm kê).
- Kỹ năng mềm: Sử dụng được các công cụ vẽ quy trình (Visily, Draw.io, Figma, v.v). Kỹ năng viết tài liệu rõ ràng, mạch lạc. Tư duy logic tốt, khả năng phân tích vấn đề.
- Ưu tiên: Từng làm việc trực tiếp với các hệ thống ERP, Odoo hoặc các phần mềm quản lý kho. Có kinh nghiệm làm việc với các sàn thương mại điện tử, E-commerce. Có khả năng truy vấn cơ bản SQL. Đọc hiểu tài liệu Tiếng Anh tốt. Trung thực, trách nhiệm, chủ động.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_27, N'TP. Hồ Chí Minh', 1);
END

-- Job #028: Backend Developer (MebiSoft)
DECLARE @CId_28 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'MebiSoft');
IF @CId_28 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Backend Developer' AND CompanyID = @CId_28)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Backend Developer', N'MÔ TẢ CÔNG VIỆC:
- Thiết kế, phát triển và duy trì các ứng dụng backend, bao gồm API, microservices và các lớp truy xuất dữ liệu.
- Phối hợp với đội frontend, đội dữ liệu và các nhóm liên quan để đảm bảo khả năng tích hợp liền mạch và hiệu năng hệ thống.
- Viết mã sạch, dễ bảo trì, có tài liệu rõ ràng và tuân thủ tiêu chuẩn kỹ thuật.
- Phân tích lỗi, xử lý sự cố và khắc phục vấn đề kỹ thuật để đảm bảo hệ thống hoạt động ổn định và tin cậy.
- Cập nhật và nghiên cứu các công nghệ, framework và xu hướng mới trong lĩnh vực backend.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được hỗ trợ xác nhận thực tập và đóng dấu báo cáo.
- Được tham gia các dự án thực tế của công ty.
- Môi trường năng động, cởi mở, khuyến khích học hỏi.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất.
- Mức hỗ trợ/ lương/ thưởng: Thỏa thuận theo năng lực.', N'YÊU CẦU ỨNG VIÊN:
- Có dự án sử dụng Python hoặc ASP.NET Core.
- Kinh nghiệm làm việc với cơ sở dữ liệu quan hệ như SQL Server hoặc PostgreSQL.
- Hiểu rõ về thiết kế và phát triển RESTful API.
- Khả năng phân tích, gỡ lỗi và giải quyết vấn đề mạnh mẽ.
- Kỹ năng giao tiếp và làm việc nhóm tốt.
- Có khả năng đọc hiểu tài liệu kỹ thuật bằng tiếng Anh.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_28, N'TP. Hồ Chí Minh', 1);
END

-- Job #029: Frontend Developer (MebiSoft)
DECLARE @CId_29 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'MebiSoft');
IF @CId_29 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Frontend Developer' AND CompanyID = @CId_29)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Frontend Developer', N'MÔ TẢ CÔNG VIỆC:
- Phát triển, tối ưu và duy trì giao diện web responsive sử dụng React.js (JavaScript hoặc TypeScript).
- Phối hợp chặt chẽ với đội backend để tích hợp API và đảm bảo hệ thống vận hành trơn tru từ đầu đến cuối.
- Làm việc với đội thiết kế UI/UX để chuyển đổi wireframe và prototype thành giao diện chất lượng cao.
- Đảm bảo khả năng tương thích đa trình duyệt và tối ưu hiển thị trên thiết bị di động.
- Tối ưu hiệu năng ứng dụng nhằm đạt tốc độ, khả năng mở rộng và khả năng bảo trì tốt.
- Tuân thủ chặt chẽ Coding Conventions (Quy chuẩn viết code) của dự án để đảm bảo mã nguồn đồng bộ, dễ đọc và dễ hiểu.
- Cập nhật xu hướng công nghệ frontend, framework và phương pháp phát triển hiện đại.
- Tham gia thu thập, tổ chức và chuẩn hóa dữ liệu từ nhiều nguồn khác nhau trong doanh nghiệp, phục vụ cho các hoạt động phân tích và ứng dụng AI.
- Hỗ trợ xử lý, phân tích và khai thác dữ liệu nhằm tìm ra insight phục vụ cho các quyết định kinh doanh, marketing và vận hành.
- Phối hợp cùng team AI/Engineering để: Chuẩn bị dữ liệu cho các bài toán Machine Learning / AI. Tham gia xây dựng hoặc hỗ trợ các hệ thống AI ứng dụng (chatbot, RAG nội bộ, ...).
- Làm quen với quy trình dữ liệu end-to-end: từ data source xử lý → phân tích → ứng dụng vào sản phẩm / hệ thống. (Lưu ý: Công việc sẽ được đào tạo và hướng dẫn theo lộ trình, không yêu cầu bạn phải làm độc lập ngay từ đầu).

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được hỗ trợ xác nhận thực tập và đóng dấu báo cáo theo yêu cầu của nhà trường.
- Được tham gia các dự án thực tế của công ty.
- Môi trường năng động, cởi mở, khuyến khích học hỏi.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất theo quy định của công ty.
- Mức hỗ trợ/ lương/ thưởng: Thỏa thuận theo năng lực và thời gian làm việc.
- Data Scientist (Applied / Business-oriented) (Intern/Trainee)
- Thông tin chung
- Chức danh công việc: Data Scientist
- Cấp bậc: Nhân viên (Intern/Trainee)
- Loại hình: Fulltime
- Được tham gia các dự án thực tế, dữ liệu thật, bài toán thật.
- Môi trường năng động, cởi mở, khuyến khích học hỏi.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất theo quy định của công ty.
- Có hỗ trợ dấu mộc thực tập đối với sinh viên.
- Mức hỗ trợ/ lương/ thưởng: Thỏa thuận theo năng lực và thời gian làm việc.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên đang theo học năm cuối hoặc mới tốt nghiệp các ngành Công nghệ thông tin, Khoa học máy tính hoặc các ngành tương đương.
- Thành thạo React.js, JavaScript hoặc TypeScript, HTML5, CSS và TailwindCSS, CSS Flexbox và CSS Grid.
- Có kinh nghiệm thực hiện các dự án cá nhân có sử dụng Fetch API hoặc Axios để lấy dữ liệu.
- Có kinh nghiệm về responsive design, kiến thức cơ bản về tối ưu SEO.
- Kỹ năng React: Hiểu cơ bản về Hooks (useState, useEffect,...), Props, State và vòng đời của Component.
- Biết sử dụng Git cơ bản (Clone, Push, Pull, Branch).
- Có khả năng đọc hiểu và chuyển đổi thiết kế từ Figma thành giao diện Web.
- Có tư duy logic tốt, khả năng tự tra cứu tài liệu (Google/Docs) và giải quyết vấn đề.
- Ưu tiên: Có sản phẩm thực tế hoặc đồ án tốt nghiệp sử dụng ReactJS/Next.js (có kèm link GitHub về sản phẩm). Biết sử dụng TailwindCSS và thư viện UI (Ant Design). Có hiểu biết về quản lý state (Zustand/Redux) là lợi thế cực lớn. Có khả năng đọc hiểu tài liệu chuyên ngành bằng Tiếng Anh tốt. Có thái độ trung thực, có trách nhiệm và chủ động trong công việc.
- Sinh viên năm cuối hoặc mới tốt nghiệp các ngành: Khoa học Dữ liệu, Công nghệ Thông tin, Trí tuệ Nhân tạo, Toán – Tin, Hệ thống thông tin hoặc các ngành tương đương.
- Có tư duy tốt về dữ liệu, logic và giải quyết vấn đề.
- Có kiến thức nền tảng về Python và Pandas, NumPy, hoặc các thư viện xử lý dữ liệu.
- Có kiến thức cơ bản về SQL và làm việc với dữ liệu dạng bảng.
- Hiểu các khái niệm cốt lõi: Phân tích dữ liệu và tìm insight, Machine Learning. Có kiến thức/kinh nghiệm cơ bản dùng Machine Learning giải quyết bài toán phân tích.
- Có hiểu biết ở mức khái niệm về Data pipeline / Data Warehouse / BI.
- Có khả năng làm việc với dữ liệu lớn, dữ liệu không đồng nhất và dữ liệu nghiệp vụ.
- Có tinh thần học hỏi, sẵn sàng làm việc với dữ liệu doanh nghiệp thực tế, bài toán mở, không có đáp án sẵn.
- Có khả năng đọc hiểu tài liệu tiếng Anh là một lợi thế. Trung thực, có trách nhiệm và chủ động.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_29, N'TP. Hồ Chí Minh', 1);
END

-- Job #030: Implementation Consultant (TrueCommerce Viet Nam)
DECLARE @CId_30 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'TrueCommerce Viet Nam');
IF @CId_30 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Implementation Consultant' AND CompanyID = @CId_30)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Implementation Consultant', N'MÔ TẢ CÔNG VIỆC:
- Chịu trách nhiệm chính trong việc thiết lập kết nối giữa đối tác thương mại và các giải pháp EDI của TrueCommerce.
- Giao tiếp với các đối tác thương mại của khách hàng để giải quyết các nhu cầu về quy trình kinh doanh, vấn đề và kỹ thuật liên quan đến kết nối EDI.
- Cấu hình cài đặt, mối quan hệ đối tác, tham chiếu chéo, v.v..
- Thực hiện kiểm thử (testing) với các đối tác thương mại và khách hàng.
- Thông báo và điều phối các hoạt động kiểm thử của đối tác thương mại cùng với khách hàng.
- Phối hợp với nhiều nhóm nội bộ để đảm bảo đáp ứng đúng ngày triển khai (go-live) mục tiêu cho khách hàng.
- Làm việc chặt chẽ với Quản lý Dự án hoặc Người triển khai để thống nhất về tiến độ công việc.
- Tham gia vào các hoạt động giải quyết vấn đề; báo cáo vượt cấp (escalate) cho các nhóm liên quan khi cần.
- Báo cáo cho ban quản lý nhóm cũng như các điều phối viên dự án có liên quan.
- Cung cấp cho nhóm mapping các phân tích cần thiết để xây dựng bản đồ dữ liệu (map) mới.
- Làm việc với nhóm mapping để đảm bảo hoàn thành các yêu cầu tạo map.
- Phối hợp với nhóm kết nối (connectivity) để đảm bảo việc thiết lập giao tiếp được thông suốt.
- Kiểm thử các map mới với đối tác và đảm bảo cung cấp các tệp kiểm thử phù hợp để thực hiện unit test chính xác.
- Phân tích và ghi lại các tài liệu về yêu cầu của đối tác thương mại.', N'YÊU CẦU ỨNG VIÊN:
- Có nền tảng về Quản lý Hệ thống Thông tin hoặc có kỹ năng phân tích nghiệp vụ.
- Ưu tiên cao ứng viên có kinh nghiệm triển khai hệ thống, hỗ trợ phần mềm, dịch vụ khách hàng.
- Có hiểu biết về FTP, AS2 hoặc X-12 và XML, CSV, các hệ thống ERP như Netsuite, Quickbook, SAGE, v.v. là một lợi thế.
- Kỹ năng tiếng Anh thành thạo cả trong giao tiếp bằng lời nói và văn bản.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_30, N'Tòa nhà Helios, Khu Công viên Phần mềm Quang Trung, Phường Trung Mỹ Tây', 1);
END

-- Job #031: Service Desk Consultant (TrueCommerce Viet Nam)
DECLARE @CId_31 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'TrueCommerce Viet Nam');
IF @CId_31 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Service Desk Consultant' AND CompanyID = @CId_31)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Service Desk Consultant', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ khách hàng khai phá tiềm năng và tạo điều kiện để họ có thể kinh doanh theo mọi hướng.
- Cung cấp hỗ trợ tuyến đầu (1st line support) cho tất cả người dùng của TrueCommerce.
- Ghi nhận tất cả các cuộc gọi và email thông qua hệ thống service desk trực tuyến, sau đó sử dụng các kỹ năng nghiệp vụ để điều tra và xử lý vấn đề.
- Báo cáo vượt cấp (escalate) bất kỳ vấn đề nào không thể tự giải quyết lên Quản lý Service Desk.
- Ưu tiên, chẩn đoán, khắc phục sự cố và quản lý đồng thời một số yêu cầu dịch vụ hoặc sự cố đang mở. Giao tiếp hiệu quả, tuân thủ mọi thỏa thuận mức dịch vụ (SLA) bằng cách nắm quyền sở hữu các vấn đề của khách hàng và theo sát cho đến khi được giải quyết.
- Đảm bảo tất cả các hệ thống của khách hàng được giám sát tích cực, mọi vấn đề được giải quyết nhanh chóng và hiệu quả. Đảm bảo giao tiếp tốt và tuân thủ các thỏa thuận mức dịch vụ.
- Xây dựng và duy trì mối quan hệ bền vững, lành mạnh với tất cả khách hàng. Đảm bảo người quản lý trực tiếp được cập nhật đầy đủ về các thành công và rủi ro.', N'YÊU CẦU ỨNG VIÊN:
- Yêu cầu kết hợp kỹ năng giao tiếp cá nhân xuất sắc với phương pháp làm việc có hệ thống.
- Kỹ năng giao tiếp tiếng Anh tốt cả bằng văn bản và lời nói; khả năng truyền đạt suy nghĩ và thông tin một cách rõ ràng, súc tích. Yêu cầu TOEIC 800+ hoặc IELTS từ 6.5 trở lên.
- Ưu tiên ứng viên có kinh nghiệm trong lĩnh vực Dịch vụ Khách hàng, Hỗ trợ Kỹ thuật hoặc lĩnh vực liên quan.
- Có tư duy định hướng dịch vụ khách hàng; chủ động tìm cách để hỗ trợ mọi người.
- Biết lắng nghe tích cực: chú ý đầy đủ đến những gì được truyền đạt, dành thời gian để hiểu rõ các vấn đề, đặt câu hỏi phù hợp và không ngắt lời sai lúc.
- Có khả năng chú ý cao đến các chi tiết; cẩn thận và kỹ lưỡng trong việc hoàn thành các nhiệm vụ được giao.
- Làm việc hiệu quả: có khả năng xử lý và giải quyết các vấn đề của khách hàng một cách nhanh chóng và chính xác.
- Có khả năng làm việc thích ứng trong một môi trường năng động và có nhịp độ nhanh.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_31, N'Tòa nhà Helios, Khu Công viên Phần mềm Quang Trung, Phường Trung Mỹ Tây', 1);
END

-- Job #032: Fresher Developer (Công ty Cổ phần IVS (Individual Systems JSC))
DECLARE @CId_32 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần IVS (Individual Systems JSC)');
IF @CId_32 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Fresher Developer' AND CompanyID = @CId_32)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Fresher Developer', N'MÔ TẢ CÔNG VIỆC:
- Tham gia chương trình đào tạo bài bản về quy trình phát triển phần mềm và kỹ năng lập trình.
- Tham gia phát triển, triển khai và bảo trì các hệ thống/phần mềm theo yêu cầu của khách hàng.
- Làm việc trong các dự án thực tế với đối tác, đặc biệt là thị trường Nhật Bản.
- Phối hợp với team để đảm bảo tiến độ và chất lượng dự án.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Trợ cấp học việc Fresher trong 4 tháng, sau đó được cân nhắc thành nhân viên chính thức với mức lương tương xứng năng lực.
- Hưởng chế độ chăm sóc iCare toàn công ty: breaktime, sinh nhật, teambuilding…
- Môi trường làm việc thân thiện, chuyên nghiệp.
- Cơ hội được đào tạo, phát triển và thăng tiến.
- Lương trả theo năng lực nhân viên, lương thử việc nhận 100% lương chính thức.
- Xét tăng lương 1 lần/năm, mức thu nhập gia tăng theo năng suất và kinh nghiệm nhân viên đóng góp thực tế vào dự án.
- Công tác phí và trợ cấp chứng chỉ ngoại ngữ và chuyên môn.
- Chính sách bảo hiểm và chăm sóc sức khỏe.
- Thưởng Tết, thưởng lễ 2/9, 30/4 (10% lương gross tùy tình hình kinh doanh)
- Thưởng thâm niên nhân viên 5 năm, 10 năm,… một chuyến du lịch trị giá 5 triệu (5 năm), 10 triệu (10 năm),… và được nghỉ 03 ngày có hưởng lương.
- Các khóa đào tạo kỹ năng và nghiệp vụ liên tục được tổ chức cho các nhóm đối tượng khác nhau.
- Quà tặng nhân viên các dịp: sinh nhật, trung thu, 8/3, Tết,…
- Du lịch ở resort tiêu chuẩn 4, 5 sao.
- Nhiều chương trình team building, câu lạc bộ ngoại khóa và các hoạt động tình nguyện.
- Tham gia các event lớn của công ty như Sinh nhật công ty, Year End Party,…
- Chính sách học bổng hấp dẫn cho con em nhân viên.
- Và nhiều chính sách hấp dẫn khác.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên mới tốt nghiệp chuyên ngành Công nghệ Thông tin hoặc các ngành liên quan.
- Có kiến thức nền tảng về lập trình và tư duy logic tốt.
- Kỹ năng giao tiếp và làm việc nhóm tốt.
- Chủ động học hỏi, có tinh thần cầu tiến.
- Có khả năng tự nghiên cứu và cập nhật công nghệ mới.
- Khá/giỏi tiếng Nhật là một lợi thế.', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_32, N'Số 180 – 182 Lý Chính Thắng, Phường Nhiêu Lộc, TP. Hồ Chí Minh', 1);
END

-- Job #033: BI Database Developer Intern (Công ty TNHH XSUNT (XSUNT Vietnam))
DECLARE @CId_33 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH XSUNT (XSUNT Vietnam)');
IF @CId_33 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'BI Database Developer Intern' AND CompanyID = @CId_33)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'BI Database Developer Intern', N'MÔ TẢ CÔNG VIỆC:
- Thực hiện quy trình ETL (Trích xuất, Chuyển đổi, Tải), phân tích dữ liệu và lập báo cáo dữ liệu.
- Hoàn thành thiết kế cơ sở dữ liệu và xử lý dữ liệu theo yêu cầu của dự án.
- Tạo báo cáo bằng Excel hoặc PowerPoint; có kiến thức về VBA là một lợi thế.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Cử nhân trở lên, chuyên ngành Khoa học Máy tính hoặc Kỹ thuật.
- Có kiến thức về cơ sở dữ liệu, am hiểu cú pháp T-SQL.
- Có kinh nghiệm thiết kế bảng (table), chỉ mục (index), thủ tục lưu trữ (stored procedure) và khung nhìn (view).
- Thành thạo MS SQL Server, MS Office và các công cụ liên quan khác.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_33, N'TP. Hồ Chí Minh', 1);
END

-- Job #034: QC/Tester (Công ty KMS Technology)
DECLARE @CId_34 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty KMS Technology');
IF @CId_34 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'QC/Tester' AND CompanyID = @CId_34)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'QC/Tester', N'MÔ TẢ CÔNG VIỆC:
- Nghiên cứu nghiệp vụ và quy trình kiểm thử của khách hàng để thực thi các hoạt động test hiệu quả.
- Phối hợp chặt chẽ với đội ngũ dự án và tham gia các buổi họp Sprint Demo trực tiếp với khách hàng.
- Xây dựng, duy trì và thực thi các bộ Test Case/Test Script.
- Phát hiện, báo cáo và theo dõi lỗi (defects) thông qua hệ thống quản lý chuyên dụng.
- Chuẩn bị và rà soát các tài liệu kiểm thử đảm bảo tính chính xác và đầy đủ.
- Đề xuất các cải tiến về chất lượng kiểm thử và báo cáo rủi ro chất lượng cho các bên liên quan.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Chế độ xét duyệt lương và thưởng hiệu suất 2 lần/năm.
- Cơ hội xây dựng các sản phẩm phần mềm quy mô lớn toàn cầu.
- Môi trường trẻ trung với các tiện ích giải trí: bi lắc, bóng bàn, phòng gym, cafe và đồ ăn nhẹ miễn phí.
- Chăm sóc sức khỏe toàn diện với gói bảo hiểm cao cấp.
- Tham gia các câu lạc bộ thể thao (bóng đá, yoga, bơi lội) và Company trip hàng năm.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc mới tốt nghiệp chuyên ngành CNTT hoặc liên quan (kinh nghiệm dưới 1 năm).
- Nền tảng IT vững chắc với GPA từ 7.5 trở lên (yêu cầu đính kèm bảng điểm).
- Tiếng Anh trình độ Upper-intermediate trở lên (nghe, nói, đọc, viết).
- Hiểu vững về phương pháp kiểm thử: Manual, Automation, API, Integration, Unit testing.
- Kỹ năng lập trình tốt (Python/Java/JavaScript) và biết sử dụng các công cụ (Selenium, Postman, Playwright...) là điểm cộng.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_34, N'TP. Hồ Chí Minh', 1);
END

-- Job #035: QC/Tester (MebiSoft)
DECLARE @CId_35 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'MebiSoft');
IF @CId_35 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'QC/Tester' AND CompanyID = @CId_35)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'QC/Tester', N'MÔ TẢ CÔNG VIỆC:
- Phân tích và đọc hiểu các yêu cầu nghiệp vụ, tài liệu đặc tả; thực hiện kiểm thử cho các tính năng của hệ thống và các luồng tích hợp.
- Viết Test Case, Test Checklist cho các tính năng mới hoặc các màn hình UI. Thực hiện kiểm thử thủ công (Manual Test) trên Web/App: Kiểm tra giao diện, chức năng,...
- Log lỗi (Bug logging) lên hệ thống (Jira/Trello) đầy đủ thông tin, hình ảnh minh họa rõ ràng.
- Thực hiện Re-test các lỗi sau khi Dev đã sửa xong.
- Hỗ trợ team trong việc chuẩn bị dữ liệu test (Test Data).
- Kiểm thử API (Postman).
- Thực hiện các công việc khác theo phân công của Team Leader / Project Manager.
- Tìm kiếm, thu thập và xác định đối tác tiềm năng (B2B) trong lĩnh vực CNTT: phát triển phần mềm, giải pháp chuyển đổi số, AI...
- Xây dựng và duy trì mối quan hệ mạnh mẽ với các đối tác hiện tại và tiềm năng.
- Làm việc chặt chẽ, lắng nghe, thấu hiểu khách hàng để đề xuất giải pháp phù hợp.
- Nghiên cứu thị trường, đối thủ, lĩnh vực theo từng sản phẩm/dịch vụ của công ty.
- Xây dựng các tài liệu bán hàng: proposal, báo giá, slide giới thiệu công ty, sản phẩm.
- Phối hợp với các phòng ban liên quan nhằm đảm bảo hoạt động kinh doanh hiệu quả.
- Tham gia các buổi họp online/offline với khách hàng và cập nhật thông tin, tiến độ làm việc trên hệ thống quản lý nội bộ.
- Tìm kiếm, thu thập và xác định đối tác tiềm năng (B2B) trong lĩnh vực CNTT: phát triển phần mềm, giải pháp chuyển đổi số, AI...
- Xây dựng và duy trì mối quan hệ mạnh mẽ với các đối tác hiện tại và tiềm năng.
- Làm việc chặt chẽ, lắng nghe, thấu hiểu khách hàng để đề xuất giải pháp phù hợp.
- Nghiên cứu thị trường, đối thủ, lĩnh vực theo từng sản phẩm/dịch vụ của công ty.
- Xây dựng các tài liệu bán hàng: proposal, báo giá, slide giới thiệu công ty, sản phẩm.
- Phối hợp với các phòng ban liên quan nhằm đảm bảo hoạt động kinh doanh hiệu quả.
- Tham gia các buổi họp online/offline với khách hàng và cập nhật thông tin, tiến độ làm việc trên hệ thống quản lý nội bộ.
- Đi dây, lắp ráp tủ điều khiển các thiết bị điện.
- Quản lý văn phòng: Tiếp nhận, xử lý công văn, quản lý, bảo trì văn phòng, thiết bị, văn phòng phẩm, điện nước.
- Quản lý hồ sơ nhân sự, quyết định liên quan.
- Theo dõi chấm công, công tác phí, phép năm.
- Soạn thảo văn bản nhân sự, lưu trữ hồ sơ.
- Hỗ trợ các công việc khác thuộc phạm vi phòng HCNS.
- Thiết kế các ấn phẩm truyền thông online (key visuals, social post, banner, cover, ads...) và offline (poster, standee, backdrop, brochure...) theo yêu cầu.
- Tham gia lên ý tưởng và thiết kế bộ nhận diện thương hiệu (Logo, Brand Identity, Brand Guidelines) cho các dự án.
- Phối hợp chặt chẽ với team Marketing/Content để hiện thực hóa ý tưởng thành hình ảnh trực quan, truyền tải đúng thông điệp.
- Quản lý chất lượng file thiết kế, đảm bảo chuẩn màu sắc và kích thước khi xuất file in ấn hoặc đăng tải digital.
- Tham gia các buổi review, tiếp thu feedback và chỉnh sửa thiết kế để đạt kết quả tốt nhất.
- Nghiên cứu các xu hướng thiết kế mới (design trends), công cụ hỗ trợ để nâng cao chất lượng sản phẩm.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được tham gia các công việc thực tế của công ty.
- Môi trường năng động, cởi mở, khuyến khích học hỏi.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất theo quy định của công ty.
- Có hỗ trợ dấu mộc thực tập đối với sinh viên.
- Mức hỗ trợ: Thỏa thuận theo năng lực và thời gian làm việc.
- IT Business Development (Fresher/Junior/Middle)
- Thông tin chung
- Vị trí: IT Business Development
- Level: Fresher/Junior/Middle
- Thời gian: Full-time
- Thu nhập: Bao gồm Lương cứng (Basic Salary) + Phụ cấp + Hoa hồng...
- IT Business Development (Intern/Trainee)
- Thông tin chung
- Vị trí: IT Business Development
- Level: Intern/Trainee
- Thời gian: Full-time
- Hỗ trợ phụ cấp thực tập/lương, xác nhận thực tập và đóng dấu mộc theo yêu cầu của nhà trường.
- Được tiếp cận quy trình kinh doanh trong môi trường công ty công nghệ; cách làm proposal, báo giá, làm việc với khách hàng doanh nghiệp.
- Trang bị kiến thức nền tảng về sản phẩm, dịch vụ và giải pháp công nghệ của công ty.
- Tham gia trực tiếp các dự án và khách hàng thực tế, tích lũy kinh nghiệm làm việc thực chiến.
- Cơ hội trở thành nhân viên chính thức sau thời gian thực tập/đào tạo nếu đạt yêu cầu, lộ trình rõ ràng lên BD Executive/Sales Executive.
- Được tham gia các dự án thực tế của công ty.
- Môi trường năng động, cởi mở, khuyến khích học hỏi.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất theo quy định của công ty.
- Có hỗ trợ dấu mộc thực tập đối với sinh viên.
- Mức hỗ trợ/ lương/ thưởng: Thỏa thuận theo năng lực và thời gian làm việc.
- Môi trường năng động, cởi mở, khuyến khích học hỏi.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất theo quy định của công ty.
- Mức hỗ trợ/ lương/ thưởng: Thỏa thuận theo năng lực và thời gian làm việc.
- Graphic Design (Intern)
- Thông tin chung
- Vị trí: Graphic Design Intern
- Loại hình: Fulltime
- Cơ hội tham gia dự án thực tế. Dần được giao ownership theo năng lực. Có lộ trình thăng tiến rõ ràng.
- Mức lương/ thưởng: Lương thoả thuận, trao đổi theo năng lực.
- Môi trường làm việc trẻ, năng động, khuyến khích sáng tạo và chia sẻ ý tưởng.
- Được hướng dẫn, đào tạo và hỗ trợ từ lead và các thành viên trong nhóm, phát triển nhanh kỹ năng UI/UX và tư duy sản phẩm. Review & feedback định kỳ, giúp bạn cải thiện kỹ năng.
- Thời gian làm việc: Thứ 2 – Thứ 6, 8:00 - 17:30.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên tốt nghiệp chuyên ngành CNTT, Hệ thống thông tin, hoặc đã hoàn thành khóa đào tạo Tester chuyên nghiệp.
- Nắm vững lý thuyết kiểm thử cơ bản: Quy trình phát triển phần mềm, Vai trò của QC/Tester trong quy trình phát triển phần mềm, Bug Life Cycle, các kỹ thuật thiết kế Test Case cơ bản.
- Cẩn thận, tỉ mỉ, thích "vạch lá tìm sâu".
- Có khả năng viết tài liệu rõ ràng, mạch lạc (để Dev đọc bug là hiểu ngay).
- Có tư duy phản biện.
- Hiểu code, biết HTML/CSS/JavaScript rất hữu ích.
- Giao tiếp tốt với BA, Dev, chủ động trao đổi và phản hồi.
- Có khả năng đọc hiểu tài liệu kỹ thuật bằng tiếng Anh.
- Tốt nghiệp các ngành liên quan đến kinh tế hoặc công nghệ thông tin, có mong muốn, thiên hướng về kinh doanh, tư vấn giải pháp trong lĩnh vực IT.
- Thành thạo các phần mềm văn phòng trong công việc. Biết dùng Figma Slides hoặc các công cụ tương tự để tạo, trình bày slide, tài liệu bán hàng là một lợi thế.
- Có kiến thức nền tảng về CNTT, hiểu các khái niệm cơ bản về phần mềm, hệ thống hoặc dịch vụ công nghệ.
- Kỹ năng giao tiếp, trình bày và tư duy logic tốt bám sát mục tiêu kinh doanh.
- Có tinh thần học hỏi, khả năng đọc hiểu và nắm bắt nhanh vấn đề.
- Có khả năng thích nghi và làm việc hiệu quả trong bối cảnh thông tin chưa đầy đủ hoặc yêu cầu chưa được định nghĩa rõ ràng từ phía khách hàng.
- Có ý chí chủ động tìm hiểu, phân tích vấn đề, đề xuất giải pháp và kiên trì theo đuổi đến khi đạt được kết quả.
- Ưu tiên ứng viên đã có kinh nghiệm tham gia các dự án liên quan đến kinh doanh, CNTT hoặc dịch vụ B2B.
- Tốt nghiệp các ngành liên quan đến kinh tế hoặc công nghệ thông tin, có mong muốn, thiên hướng về kinh doanh, tư vấn giải pháp trong lĩnh vực IT.
- Thành thạo các phần mềm văn phòng trong công việc. Biết dùng Figma Slides hoặc các công cụ tương tự để tạo, trình bày slide, tài liệu bán hàng là một lợi thế.
- Có kiến thức nền tảng về CNTT, hiểu các khái niệm cơ bản về phần mềm, hệ thống hoặc dịch vụ công nghệ.
- Kỹ năng giao tiếp, trình bày và tư duy logic tốt bám sát mục tiêu kinh doanh.
- Có tinh thần học hỏi, khả năng đọc hiểu và nắm bắt nhanh vấn đề.
- Có khả năng thích nghi và làm việc hiệu quả trong bối cảnh thông tin chưa đầy đủ hoặc yêu cầu chưa được định nghĩa rõ ràng từ phía khách hàng.
- Có ý chí chủ động tìm hiểu, phân tích vấn đề, đề xuất giải pháp và kiên trì theo đuổi đến khi đạt được kết quả.
- Ưu tiên ứng viên đã có kinh nghiệm tham gia các dự án liên quan đến kinh doanh, CNTT hoặc dịch vụ B2B.
- Tham gia vào quá trình sản xuất bo mạch điện tử: Thiết kế, hàn mạch, kiểm tra đo đạc.
- Kết hợp với bộ phận R&D để nghiên cứu, phát triển các sản phẩm mới.
- Các công việc liên quan khác theo sự phân công của quản lý.
- Tốt nghiệp Đại học/Cao đẳng chuyên ngành Tự động hóa Công nghiệp, Điện - Điện tử, Cơ - Điện tử hoặc các chuyên ngành liên quan.
- Chấp nhận sinh viên năm cuối có thể làm việc fulltime.
- Có kinh nghiệm lắp ráp tủ điện, hiểu và sử dụng được các khí cụ điện cơ bản như MCCB, Contactor, Ro-le, v.v.
- Có kinh nghiệm lập trình MCU (STM32, PIC, ESP32,...).
- Có kiến thức tốt về điện tử cơ bản.
- Có kiến thức về các chuẩn giao tiếp: UART, RS232, RS485.
- Biết sử dụng phần mềm thiết kế PCB là một lợi thế.
- Có niềm đam mê với điện tử, có tinh thần chủ động tự giác học hỏi.
- Có khả năng đọc hiểu tài liệu chuyên ngành bằng Tiếng Anh.
- Tốt nghiệp Cao đẳng/ Đại học chuyên ngành Nhân sự, Luật hoặc các ngành liên quan.
- Có kinh nghiệm từ 03 đến 06 tháng.
- Sử dụng thành thạo các công cụ tin học văn phòng (Word, Excel).
- Trau chuốt từng chi tiết nhỏ (pixel-perfect), có tư duy giải quyết vấn đề qua hình ảnh.
- Học nhanh, thích nghi tốt, không ngại thử thách với các phong cách thiết kế khác nhau.
- Kỹ năng teamwork tốt, chủ động giao tiếp và làm rõ yêu cầu (brief) với các bộ phận liên quan trước khi thực hiện.
- Chủ động, có trách nhiệm trong công việc, tuân thủ deadline và có tinh thần cầu tiến. Tích cực, cởi mở đón nhận feedback thẳng thắn để hoàn thiện sản phẩm. Thích nghi được với sự hỗn loạn.
- Kĩ năng không bắt buộc (có là lợi thế): Có hiểu biết về Al và có thể ứng dụng trong quy trình thiết kế. Có kĩ năng edit video, biết sử dụng Capcut hoặc Pr. Ưu tiên có kinh nghiệm ở vị trí tương đương. Có niềm đam mê với tư duy hình ảnh và bố cục.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_35, N'TP. Hồ Chí Minh', 1);
END

-- Job #036: Cloud Intern / Fresher (Công ty Cổ phần Hạ tầng Viễn thông CMC)
DECLARE @CId_36 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Hạ tầng Viễn thông CMC');
IF @CId_36 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Cloud Intern / Fresher' AND CompanyID = @CId_36)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Cloud Intern / Fresher', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ triển khai và vận hành hệ thống trên nền tảng Cloud (AWS/Azure/GCP)
- Tham gia quản lý tài nguyên Cloud (VM, Storage, Network)
- Hỗ trợ xây dựng CI/CD, container (Docker/Kubernetes)
- Monitoring và tối ưu hệ thống

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Tham gia các dự án Cloud thực tế
- Được đào tạo theo lộ trình Cloud/DevOps
- Cơ hội trở thành nhân viên chính thức tại CMC Telecom', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên chuyên ngành CNTT hoặc liên quan
- Có kiến thức nền tảng về Linux và Networking
- Ưu tiên:
- Có trải nghiệm Cloud (AWS free tier, Azure…)
- Có hiểu biết về Docker
- Đối với Fresher
- Tốt nghiệp chuyên ngành liên quan
- Hiểu các khái niệm Cloud (IaaS, PaaS)
- Có kiến thức về Linux và Networking
- Ưu tiên:
- Có chứng chỉ AWS/Azure
- Có project triển khai hệ thống trên Cloud
- Yêu cầu bổ sung
- Có định hướng phát triển theo Cloud/DevOps
- Có lộ trình học chứng chỉ rõ ràng
- Hồ sơ thể hiện các project triển khai thực tế', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_36, N'Việt Nam (Hạ tầng ISP / Data Center)', 1);
END

-- Job #037: System Intern / Fresher (Công ty Cổ phần Hạ tầng Viễn thông CMC)
DECLARE @CId_37 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Hạ tầng Viễn thông CMC');
IF @CId_37 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'System Intern / Fresher' AND CompanyID = @CId_37)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'System Intern / Fresher', N'MÔ TẢ CÔNG VIỆC:
- Tham gia vận hành, quản trị hệ thống hạ tầng IT (Windows/Linux)
- Hỗ trợ triển khai, cấu hình các dịch vụ như Active Directory, DNS, DHCP
- Thực hiện monitoring hệ thống và hỗ trợ xử lý sự cố cơ bản
- Tham gia triển khai môi trường ảo hóa (VMware/Hyper-V)
- Phối hợp với các bộ phận liên quan trong quá trình vận hành

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được đào tạo theo lộ trình System → Cloud → MultiCloud
- Làm việc với hệ thống thực tế tại Data Center/Cloud
- Được mentor bởi đội ngũ chuyên gia hàng đầu tại CMC Telecom
- Cơ hội trở thành nhân viên chính thức tại CMC Telecom', N'YÊU CẦU ỨNG VIÊN:
- Đối với
- Intern
- Sinh viên năm 3, 4 chuyên ngành CNTT hoặc tương đương
- Có kiến thức nền tảng về hệ điều hành Windows/Linux và networking cơ bản
- Có định hướng phát triển theo System/Infrastructure
- Ưu tiên:
- Có kinh nghiệm lab (VMware, VirtualBox, Linux Server…)
- Có project hoặc đồ án liên quan đến hệ thống
- Đối với Fresher
- Tốt nghiệp chuyên ngành CNTT hoặc liên quan
- Nắm vững kiến thức về Windows Server / Linux, AD, DNS, DHCP
- Có hiểu biết cơ bản về ảo hóa
- Ưu tiên:
- Có chứng chỉ (MCSA, Linux…) hoặc tương đương
- Có kinh nghiệm thực tập hoặc project thực tế
- Yêu cầu bổ sung
- Có định hướng phát triển theo System → Cloud
- Chủ động học hỏi, có khả năng tự nghiên cứu
- Hồ sơ thể hiện rõ lộ trình phát triển và các nội dung đã thực hành
- Các project, hoặc cuộc thi đã tham gia, vai trò cụ thể', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_37, N'Việt Nam (Hạ tầng ISP / Data Center)', 1);
END

-- Job #038: Network Intern / Fresher (Công ty Cổ phần Hạ tầng Viễn thông CMC)
DECLARE @CId_38 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Hạ tầng Viễn thông CMC');
IF @CId_38 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Network Intern / Fresher' AND CompanyID = @CId_38)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Network Intern / Fresher', N'MÔ TẢ CÔNG VIỆC:
- Tham gia vận hành, giám sát hệ thống mạng tại Trung tâm NOC (24/7)
- Hỗ trợ cấu hình, triển khai và kiểm tra thiết bị:
- Router, Switch (Cisco/Juniper/Huawei…)
- Firewall, Load Balancer (cơ bản)
- Thực hiện monitoring hệ thống qua các công cụ NMS, Syslog, SNMP
- Hỗ trợ phân tích và xử lý các sự cố mạng: Connectivity issue, latency, packet loss
- Tham gia triển khai các dự án: Mạng nội bộ (LAN), WAN, MPLS, Internet
- Thực hiện cập nhật tài liệu kỹ thuật, sơ đồ mạng, checklist vận hành

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Đào tạo theo lộ trình
- Tham gia vận hành hệ thống hạ tầng quy mô ISP/ Data Center
- Được mentor bởi các chuyên gia hàng đầu tại CMC Telecom
- Có cơ hội tham gia thực hành lab, hoặc các dự án với Khách hàng
- Cơ hội được trở thành nhân sự chính thức tại CMC Telecom', N'YÊU CẦU ỨNG VIÊN:
- Intern
- Sinh viên năm 3, 4 chuyên ngành CNTT, Mạng máy tính, Viễn thông
- Nắm vững kiến thức đã học:
- TCP/IP, OSI Model
- Subnetting, VLAN, Routing cơ bản
- Hiểu được nguyên lý hoạt động của network (không chỉ học lý thuyết)
- Ưu tiên:
- Có lab thực hành: Packet Tracer / GNS3 / EVE-NG
- Có khả năng tự build topology mạng cơ bản
- Đang học hoặc có plan học CCNA
- Fresher
- Tốt nghiệp chuyên ngành liên quan
- Nắm được:
- VLAN, STP, NAT
- Routing: Static, OSPF (cơ bản), BGP (overview)
- Có khả năng troubleshoot cơ bản
- Ưu tiên:
- Có CCNA hoặc tương đương
- Có kinh nghiệm thực tập / lab nâng cao
- 3. Yêu cầu về định hướng & CV
- Có định hướng phát triển rõ ràng theo Network/ Infrastructure
- Có lộ trình học cụ thể: CCNA → CCNP → Network Specialist
- CV cần thể hiện:
- Lab đã thực hiện (mô tả cụ thể)
- Sơ đồ/network design nếu có
- Các lỗi đã từng xử lý & cách giải quyết', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_38, N'Việt Nam (Hạ tầng ISP / Data Center)', 1);
END

-- Job #039: Security Intern / Fresher (Công ty Cổ phần Hạ tầng Viễn thông CMC)
DECLARE @CId_39 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Hạ tầng Viễn thông CMC');
IF @CId_39 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Security Intern / Fresher' AND CompanyID = @CId_39)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Security Intern / Fresher', N'MÔ TẢ CÔNG VIỆC:
- Tham gia giám sát, vận hành hệ thống an toàn thông tin (SOC/NOC)
- Hỗ trợ phân tích cảnh báo bảo mật từ SIEM, IDS/IPS, Firewall
- Hỗ trợ kiểm tra, đánh giá lỗ hổng bảo mật cơ bản
- Tham gia xử lý sự cố an ninh thông tin
- Hỗ trợ triển khai các giải pháp bảo mật

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Đào tạo theo lộ trình Security → Cloud Security
- Làm việc với hệ thống SOC thực tế
- Cơ hội phát triển thành Security Engineer', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên chuyên ngành CNTT, An toàn thông tin hoặc liên quan
- Có kiến thức nền tảng về networking và bảo mật cơ bản
- Ưu tiên:
- Tham gia các cuộc thi CTF hoặc có lab bảo mật
- Có tìm hiểu các công cụ như Kali Linux, Wireshark
- Đối với Fresher
- Tốt nghiệp chuyên ngành liên quan
- Hiểu các khái niệm cơ bản về SIEM, IDS/IPS, Firewall
- Có kiến thức về hệ điều hành Windows/Linux
- Ưu tiên:
- Có chứng chỉ Security+, CEH hoặc tương đương
- Có project hoặc kinh nghiệm thực hành về bảo mật
- Yêu cầu bổ sung
- Có định hướng phát triển theo lĩnh vực Security
- Chủ động học hỏi và thực hành ngoài chương trình đào tạo
- Các đề án, hoạt động hoặc cuộc thi từng tham gia, vai trò cụ thể', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_39, N'Việt Nam (Hạ tầng ISP / Data Center)', 1);
END

-- Job #040: Data & AI Intern / Fresher (Công ty Cổ phần Hạ tầng Viễn thông CMC)
DECLARE @CId_40 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Hạ tầng Viễn thông CMC');
IF @CId_40 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Data & AI Intern / Fresher' AND CompanyID = @CId_40)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Data & AI Intern / Fresher', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ thu thập, xử lý và làm sạch dữ liệu
- Tham gia xây dựng báo cáo, dashboard
- Hỗ trợ phát triển mô hình Machine Learning cơ bản
- Làm việc với hệ thống dữ liệu (SQL/NoSQL)

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được đào tạo theo lộ trình Data → AI
- Làm việc với dữ liệu thực tế
- Cơ hội trở thành Data/AI Engineer', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên chuyên ngành CNTT, Khoa học dữ liệu, AI
- Có kiến thức cơ bản về Python, SQL và Data/ML
- Ưu tiên:
- Có project cá nhân (Kaggle, GitHub…)
- Có kinh nghiệm xử lý dữ liệu
- Đối với Fresher
- Tốt nghiệp chuyên ngành liên quan
- Nắm được các thuật toán Machine Learning cơ bản
- Có khả năng làm việc với Python/SQL
- Ưu tiên:
- Có project thực tế
- Có kinh nghiệm với BI tools hoặc Cloud
- Yêu cầu bổ sung
- Có định hướng phát triển theo Data/AI
- Có portfolio hoặc project rõ ràng
- Hồ sơ thể hiện quá trình học tập và phát triển', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_40, N'Việt Nam (Hạ tầng ISP / Data Center)', 1);
END

-- Job #041: Thực Tập Sinh Hỗ Trợ Sự Kiện và Phát Triển Đối Tác (Công ty Cổ phần Giải Pháp CareerViet)
DECLARE @CId_41 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Giải Pháp CareerViet');
IF @CId_41 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực Tập Sinh Hỗ Trợ Sự Kiện và Phát Triển Đối Tác' AND CompanyID = @CId_41)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực Tập Sinh Hỗ Trợ Sự Kiện và Phát Triển Đối Tác', N'MÔ TẢ CÔNG VIỆC:
- Mục tiêu: Hỗ trợ team Partnership trong các công việc vận hành, theo dõi và triển khai hoạt động hợp tác với đối tác (trường đại học, doanh nghiệp, hiệp hội, media…), đồng thời học hỏi quy trình phát triển đối tác trong môi trường doanh nghiệp.
- Hỗ trợ quản lý & theo dõi đối tác
- Hỗ trợ triển khai các hoạt động hợp tác như:
- Chuẩn bị checklist cho các chương trình hợp tác tại các trường Đại học/Cao Đẳng như: Jobfair; Hội thảo / Webinar; Sự kiện tuyển dụng / Co-branding
- Hỗ trợ user hoặc booth tại sự kiện theo hướng dẫn của quản lý
- Phối hợp với các bộ phận liên quan để đảm bảo hoạt động được triển khai đúng kế hoạch
- Hỗ trợ tổng hợp thông tin, dữ liệu sau chương trình
- Hỗ trợ soạn thảo & chuẩn bị tài liệu:
- Chuẩn bị tài liệu giới thiệu Công ty, proposal hợp tác theo hướng dẫn
- Cập nhật và chỉnh sửa tài liệu theo yêu cầu của quản lý
- Báo cáo & tổng hợp dữ liệu:
- Hỗ trợ tổng hợp báo cáo partnership định kỳ (tuần/tháng)
- Cập nhật số liệu, phân loại đối tác và chương trình hợp tác
- Chuẩn bị dữ liệu phục vụ báo cáo nội bộ
- Thực hiện các công việc hỗ trợ khác theo phân công

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Có hỗ trợ phụ cấp thực tập
- Được đào tạo thực tế về quy trình phát triển & vận hành partnership
- Có cơ hội tham gia các chương trình, sự kiện hợp tác của Công ty
- Được hỗ trợ xác nhận thực tập và dấu mộc theo quy định', N'YÊU CẦU ỨNG VIÊN:
- Cởi mở, chủ động và có trách nhiệm trong công việc
- Cẩn thận, có trách nhiệm, đảm bảo đúng deadline
- Chủ động, nhiệt tình và có khả năng làm việc độc lập cũng như theo nhóm
- Có thể làm việc từ 4 tháng trở lên
- Đảm bảo được thời gian làm việc ít nhất 4 ngày / tuần
- Có mong muốn học hỏi và phát triển trong lĩnh vực Partnership / Business / Marketing
- Sinh viên năm 3–4 hoặc mới tốt nghiệp các ngành: Quản trị Kinh doanh, Marketing, Nhân sự, Kinh tế, Truyền thông hoặc các ngành liên quan
- Ưu tiên:
- Ứng viên đã hoặc đang tham gia Ban chủ nhiệm / Ban điều hành / Thành viên nòng cốt của: Câu lạc bộ sinh viên; Đội / Nhóm học thuật – phong trào; Ban tổ chức các chương trình, sự kiện tại các trường Đại học – Cao đẳng
- Ứng viên có kinh nghiệm phối hợp tổ chức sự kiện, làm việc với nhiều bên liên quan trong môi trường sinh viên là lợi thế', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_41, N'TP. Hồ Chí Minh', 1);
END

-- Job #042: AI Project Intern (Công ty Cổ phần Giải Pháp CareerViet)
DECLARE @CId_42 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Giải Pháp CareerViet');
IF @CId_42 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'AI Project Intern' AND CompanyID = @CId_42)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'AI Project Intern', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ triển khai các dự án AI trong tổ chức
- Hỗ trợ theo dõi và giám sát tiến độ dự án nhằm đảm bảo hoàn thành đúng thời hạn
- Cập nhật thông tin dự án và tổng hợp báo cáo định kỳ cho các bên liên quan
- Chuẩn bị và duy trì tài liệu trong suốt quá trình triển khai dự án
- Tham gia kiểm thử các công cụ AI và quy trình tự động hóa để đảm bảo hiệu quả
- Nghiên cứu, tìm hiểu và thử nghiệm các công cụ AI mới nhằm hỗ trợ hoạt động kinh doanh
- Ghi lại kết quả nghiên cứu và chia sẻ các insight/đề xuất với đội nhóm
- Hỗ trợ tối ưu hóa quy trình bằng cách xác định các cơ hội cải tiến
- Hỗ trợ xây dựng các workflow tự động hóa đơn giản nhằm nâng cao năng suất
- Cập nhật tài liệu hướng dẫn sử dụng AI trong công việc hằng ngày
- Ghi nhận các vấn đề phát sinh trong quá trình triển khai và đề xuất giải pháp
- Hỗ trợ các công việc khác theo phân công của Ban Giám đốc và các phòng ban liên quan', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3, năm 4 hoặc sinh viên mới tốt nghiệp
- Ưu tiên các chuyên ngành: Công nghệ Thông tin, Hệ thống Thông tin, Phân tích Dữ liệu Kinh doanh hoặc các ngành liên quan
- Có khả năng sử dụng cơ bản các công cụ AI như ChatGPT, Gemini, Claude hoặc các công cụ AI khác
- Có khả năng sử dụng các công cụ Microsoft Office
- Chủ động trong công việc và có tinh thần học hỏi
- Có hứng thú khám phá các công nghệ mới
- Có khả năng làm việc với nhiều phòng ban khác nhau
- Cẩn thận khi làm việc với dữ liệu và tài liệu', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_42, N'TP. Hồ Chí Minh', 1);
END

-- Job #043: Fresher .Net (Công ty TNHH Phần mềm FPT)
DECLARE @CId_43 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Phần mềm FPT');
IF @CId_43 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Fresher .Net' AND CompanyID = @CId_43)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Fresher .Net', N'MÔ TẢ CÔNG VIỆC:
- FPT Software Nha Trang đang tìm kiếm các bạn sinh viên sắp ra trường để tham gia vào dự án phát triển phần mềm với quy mô lớn.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Có cơ hội học tập và làm việc trong các dự án thực tế với các khách hàng lớn của công ty, được học hỏi về mô hình và các phương pháp phát triển phần mềm như Waterfall, Agile, Scrum...
- Được tham gia khóa đào tạo chuyên sâu về lập trình từ 3-6 tháng.
- Cơ hội trở thành lập trình viên .Net Developer tại FPT Software.
- Cơ hội phát triển các kỹ năng cá nhân bao gồm kỹ năng ngoại ngữ, kỹ năng mềm, kỹ năng tuyển dụng và trải nghiệm các hoạt động văn hóa, thể thao tại công ty.
- Có cơ hội đi onsite tại Mỹ, Hàn Quốc, Singapore, Nhật Bản,...
- Được hưởng các chế độ đãi ngộ của FPT Software khi trở thành nhân viên chính thức.
- Trải nghiệm văn hóa đặc trưng, môi trường làm việc hiện đại bậc nhất Việt Nam tại các Campus của FPT Software.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên đã hoặc sắp tốt nghiệp chuyên ngành Công nghệ thông tin, Kỹ thuật phần mềm, Công nghệ phần mềm hoặc các chuyên ngành liên quan,...
- Nắm vững kiến thức lập trình cơ bản: Lập trình hướng đối tượng (OOP); C#, .Net, MVC, ASP.NET Core, ASP.NET API.
- Có khả năng đọc hiểu & giao tiếp tiếng Anh tốt, tương đương TOEIC 650 / IELTS 6.0 trở lên.
- Ưu tiên ứng viên có điểm GPA từ 3.2 trở lên.
- Tham gia đào tạo/làm việc Full-time từ Thứ 2 - Thứ 6 (8h00-17h00).', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_43, N'TP. Hồ Chí Minh', 1);
END

-- Job #044: Fresher Cobol (Công ty TNHH Phần mềm FPT)
DECLARE @CId_44 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Phần mềm FPT');
IF @CId_44 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Fresher Cobol' AND CompanyID = @CId_44)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Fresher Cobol', N'MÔ TẢ CÔNG VIỆC:
- FPT Software Nha Trang đang tìm kiếm các bạn sinh viên sắp ra trường để tham gia vào dự án phát triển phần mềm với quy mô lớn.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Có cơ hội học tập và làm việc trong các dự án thực tế với các khách hàng lớn của công ty, được học hỏi về mô hình và các phương pháp phát triển phần mềm như Waterfall, Agile, Scrum...
- Được tham gia khóa đào tạo chuyên sâu về lập trình từ 3-6 tháng.
- Cơ hội trở thành lập trình viên .Net Developer tại FPT Software.
- Cơ hội phát triển các kỹ năng cá nhân bao gồm kỹ năng ngoại ngữ, kỹ năng mềm, kỹ năng tuyển dụng và trải nghiệm các hoạt động văn hóa, thể thao tại công ty.
- Có cơ hội đi onsite tại Mỹ, Hàn Quốc, Singapore, Nhật Bản,...
- Được hưởng các chế độ đãi ngộ của FPT Software khi trở thành nhân viên chính thức.
- Trải nghiệm văn hóa đặc trưng, môi trường làm việc hiện đại bậc nhất Việt Nam tại các Campus của FPT Software.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên đã hoặc sắp tốt nghiệp chuyên ngành Công nghệ thông tin, Kỹ thuật phần mềm, Công nghệ phần mềm hoặc các chuyên ngành liên quan,...
- Có kiến thức cơ bản về lập trình (ít nhất đã học 1 ngôn ngữ: C/Java/C#/Python...).
- Hiểu các khái niệm nền tảng: Biến, kiểu dữ liệu, điều kiện, vòng lặp; Logic xử lý chương trình.
- Có kiến thức cơ bản về Cơ sở dữ liệu: Khái niệm table, column, primary key; Biết viết câu lệnh SQL cơ bản (SELECT, INSERT, UPDATE,...).
- Có khả năng đọc hiểu & giao tiếp tiếng Anh tốt, tương đương TOEIC 650 / IELTS 6.0 trở lên.
- Ưu tiên ứng viên có điểm GPA từ 3.2 trở lên.
- Tham gia đào tạo/làm việc Full-time từ Thứ 2 - Thứ 6 (8h00-17h00).', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_44, N'TP. Hồ Chí Minh', 1);
END

-- Job #045: Fresher Manual Tester (Công ty TNHH Phần mềm FPT)
DECLARE @CId_45 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Phần mềm FPT');
IF @CId_45 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Fresher Manual Tester' AND CompanyID = @CId_45)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Fresher Manual Tester', N'MÔ TẢ CÔNG VIỆC:
- Tham gia các dự án phát triển hệ thống quản lý nhân sự, tài chính, kho bãi và logistics tích hợp trong lĩnh vực viễn thông cho các khách hàng Nhật Bản.
- Hỗ trợ tổ chức các buổi workshop và thực hiện Conference Room Pilots (CRP) với người dùng cuối để tư vấn và chốt tài liệu yêu cầu cùng giao diện/trải nghiệm người dùng (UI/UX).
- Thực hiện kiểm thử phần mềm thủ công dựa trên các tài liệu thiết kế (thiết kế cơ bản và thiết kế kiến trúc).
- Tập trung vào: Xây dựng nền tảng kiểm thử vững chắc (kịch bản kiểm thử, quản lý lỗi, thực thi); Nhân sự kiểm thử cho công việc của Oddspark; Sử dụng AI để tạo kịch bản kiểm thử (TCs); Kiểm thử API; Sử dụng Git.
- Tham gia đánh giá hệ thống sau triển khai, hỗ trợ Kiểm thử Chấp nhận của Người dùng (UAT) và hướng dẫn người dùng cách sử dụng hệ thống.
- Báo cáo kết quả kiểm thử, phối hợp với các thành viên trong dự án để giải quyết lỗi (bugs) và đóng góp vào việc cải tiến sản phẩm.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Gói thu nhập hấp dẫn theo thỏa thuận.
- Môi trường làm việc toàn cầu, hòa nhập với các sự kiện giao lưu văn hóa diễn ra hàng tháng.
- Cơ hội trải nghiệm quốc tế và phát triển nghề nghiệp tại nhiều địa điểm trên toàn cầu.
- Các chế độ phúc lợi cân bằng giữa công việc và cuộc sống nhằm hỗ trợ sức khỏe của nhân viên.
- Được tài trợ tham gia các khóa đào tạo để phát triển bản thân.', N'YÊU CẦU ỨNG VIÊN:
- Có bằng Cử nhân chuyên ngành Khoa học Máy tính, Công nghệ Thông tin hoặc các lĩnh vực liên quan (chào đón các bạn sinh viên mới ra trường nếu đáp ứng được các yêu cầu về kỹ năng).
- Năng lực tiếng Anh: Điểm TOEIC 750 / IELTS 6.0 hoặc chứng chỉ tiếng Nhật JLPT N3 trở lên.
- Có khả năng đọc hiểu tài liệu và giao tiếp với khách hàng bằng tiếng Nhật hoặc tiếng Anh.
- Ưu tiên các ứng viên đã từng học tập/làm việc trong môi trường Nhật Bản hoặc có kiến thức về các lĩnh vực: sản xuất, logistics, nhân sự hoặc tài chính.
- Không yêu cầu kinh nghiệm; ứng viên sẽ được đào tạo toàn diện về quy trình, tài liệu và các kỹ năng làm việc với khách hàng Nhật Bản. Ưu tiên có tư duy kiểm thử (testing mindset), kỹ năng về cơ sở dữ liệu và API.
- Có kỹ năng giải quyết vấn đề tốt, khả năng làm việc nhóm và tinh thần tự học hỏi.', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_45, N'TP. Hồ Chí Minh', 1);
END

-- Job #046: Phòng Phát triển Ứng dụng (Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín)
DECLARE @CId_46 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín');
IF @CId_46 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Phòng Phát triển Ứng dụng' AND CompanyID = @CId_46)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Phòng Phát triển Ứng dụng', N'MÔ TẢ CÔNG VIỆC:
- Chuyên viên Phát triển ứng dụng (Java Developer, Mobile Developer, DevOps Engineer).', N'YÊU CẦU ỨNG VIÊN:
- Chuyên viên Tích hợp hệ thống (Java Developer).', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_46, N'TP. Hồ Chí Minh', 1);
END

-- Job #047: Phòng Kỹ thuật Hạ tầng (Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín)
DECLARE @CId_47 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín');
IF @CId_47 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Phòng Kỹ thuật Hạ tầng' AND CompanyID = @CId_47)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Phòng Kỹ thuật Hạ tầng', N'MÔ TẢ CÔNG VIỆC:
- Chuyên viên Dịch vụ hệ thống.', N'YÊU CẦU ỨNG VIÊN:
- Chuyên viên Quản trị Cơ sở dữ liệu (DBA).', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_47, N'TP. Hồ Chí Minh', 1);
END

-- Job #048: Phòng An toàn Thông tin (Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín)
DECLARE @CId_48 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín');
IF @CId_48 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Phòng An toàn Thông tin' AND CompanyID = @CId_48)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Phòng An toàn Thông tin', N'MÔ TẢ CÔNG VIỆC:
- Chuyên viên Điều hành an toàn thông tin.', N'YÊU CẦU ỨNG VIÊN:
- Chuyên viên Đánh giá bảo mật.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_48, N'TP. Hồ Chí Minh', 1);
END

-- Job #049: Phòng Vận hành Ứng dụng (Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín)
DECLARE @CId_49 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Ngân hàng Thương mại Cổ phần Sài Gòn Thương Tín');
IF @CId_49 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Phòng Vận hành Ứng dụng' AND CompanyID = @CId_49)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Phòng Vận hành Ứng dụng', N'MÔ TẢ CÔNG VIỆC:
- Tham gia hỗ trợ xây dựng, phát triển, triển khai và vận hành các hệ thống công nghệ thông tin của Ngân hàng.
- Hỗ trợ các dự án chuyển đổi số, ngân hàng số, ứng dụng nội bộ và nền tảng dữ liệu theo định hướng của Ngân hàng.
- Phối hợp với các đơn vị nghiệp vụ và đội ngũ chuyên môn để tìm hiểu, tiếp nhận yêu cầu và hỗ trợ triển khai giải pháp công nghệ.
- Tham gia hỗ trợ kiểm thử (testing), vận hành và giám sát hệ thống dưới sự hướng dẫn của cán bộ phụ trách.
- Thực hiện các công việc khác theo phân công nhằm nâng cao kỹ năng và hiểu biết thực tế.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 4 hoặc sắp tốt nghiệp các chuyên ngành: Công nghệ thông tin, Kỹ thuật phần mềm, Hệ thống thông tin, Khoa học máy tính hoặc tương đương.
- Có kiến thức nền tảng hoặc định hướng phát triển trong một trong các lĩnh vực:
- Java Developer
- Frontend Developer
- Mobile Developer
- DevOps Engineer
- Data Analyst/ Engineer/ Science
- Có tư duy logic, khả năng học hỏi nhanh và chủ động trong công việc.
- Có tinh thần trách nhiệm, thái độ cầu tiến và nghiêm túc trong quá trình thực tập.
- Có thể thực tập tối thiểu 3 tháng (ưu tiên full-time hoặc tối thiểu 6 buổi/ tuần ).', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_49, N'TP. Hồ Chí Minh', 1);
END

-- Job #050: UI/UX Designer (Intern/Trainee) (MebiSoft)
DECLARE @CId_50 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'MebiSoft');
IF @CId_50 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'UI/UX Designer (Intern/Trainee)' AND CompanyID = @CId_50)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'UI/UX Designer (Intern/Trainee)', N'MÔ TẢ CÔNG VIỆC:
- Tham gia thiết kế giao diện cho desktop và mobile theo yêu cầu. Hiểu về responsive design (thành thạo auto-layout trong Figma).
- Hỗ trợ các hoạt động UX như xây dựng user flow, wireframe, prototype và tối ưu trải nghiệm người dùng.
- Áp dụng nguyên lý thiết kế và tham gia xây dựng, duy trì design system để đảm bảo tính nhất quán cho sản phẩm.
- Tạo prototype tương tác bằng Figma để truyền tải rõ ràng ý tưởng thiết kế. Làm việc chặt chẽ với BA và team design để nắm yêu cầu và đưa ra giải pháp thiết kế phù hợp.
- Phối hợp với developer và QA khi handoff để đảm bảo thiết kế lên đúng và đủ. Tham gia các buổi review, tiếp thu feedback và cải thiện thiết kế liên tục.
- Nghiên cứu các xu hướng UI/UX, best practices và công cụ mới để nâng cao quy trình làm việc.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được tham gia các dự án thực tế của công ty. Dần được giao ownership theo năng lực.
- Môi trường năng động, cởi mở, khuyến khích học hỏi, sáng tạo và chia sẻ ý tưởng.
- Được hướng dẫn, đào tạo và hỗ trợ từ lead và các thành viên trong nhóm, giúp phát triển nhanh kỹ năng UI/UX và tư duy sản phẩm.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất theo quy định của công ty.', N'YÊU CẦU ỨNG VIÊN:
- Từng tham gia các khoá học về UI/UX.
- Nhanh nhạy trong việc nắm bắt thị hiếu, thẩm mỹ. Cẩn thận, tỉ mỉ, chi tiết, mắt thẩm mỹ tốt, tư duy thiết kế rõ ràng, có sự tò mò và luôn đặt câu hỏi cũng như biết tại sao đằng sau mỗi lựa chọn thiết kế.
- Học nhanh, thích nghi tốt, sẵn sàng thử thách và cập nhật kiến thức mới.
- Chủ động, có trách nhiệm trong công việc được giao, hoàn thành đúng hạn, có tinh thần cầu tiến. Tích cực, cởi mở đón nhận feedback.
- Biết về motion, thích vẽ các sơ đồ ở góc isometric, 3D là lợi thế.
- Có hiểu biết về AI trong quy trình thiết kế là một điểm cộng.
- Kỹ năng teamwork, giao tiếp hiệu quả, chủ động hỏi khi chưa rõ hoặc không hiểu với các team liên quan (rất quan trọng).', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_50, N'TP. Hồ Chí Minh', 1);
END

-- Job #051: Social Media (Intern/Trainee) (MebiSoft)
DECLARE @CId_51 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'MebiSoft');
IF @CId_51 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Social Media (Intern/Trainee)' AND CompanyID = @CId_51)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Social Media (Intern/Trainee)', N'MÔ TẢ CÔNG VIỆC:
- Lên kế hoạch và quản lý nội dung Social Media cho các kênh truyền thông của công ty (Facebook, Tiktok, LinkedIn, Website…).
- Xây dựng content calendar theo tháng cho các hoạt động marketing, sản phẩm và dịch vụ phần mềm của công ty.
- Sáng tạo nội dung truyền thông gồm: Bài viết social media, nội dung website, nội dung truyền thông thương hiệu và sản phẩm.
- Thiết kế visual social media, banner, poster phục vụ các chiến dịch truyền thông.
- Phối hợp sản xuất hình ảnh và video truyền thông (chụp ảnh, quay video, concept nội dung khi cần).
- Hỗ trợ triển khai các hoạt động PR, truyền thông sự kiện, lễ ký kết hợp tác và hoạt động nội bộ của công ty.
- Theo dõi, đo lường và báo cáo hiệu quả các kênh social media.
- Phối hợp với các phòng ban để xây dựng nội dung phù hợp với định hướng thương hiệu.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được hỗ trợ xác nhận thực tập và đóng dấu báo cáo theo yêu cầu của nhà trường.
- Môi trường năng động, cởi mở, khuyến khích học hỏi trong lĩnh vực công nghệ và chuyển đổi số.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất theo quy định của công ty.
- Cơ hội phát triển kỹ năng Digital Marketing, Branding và Content Strategy.', N'YÊU CẦU ỨNG VIÊN:
- Có khả năng viết content tốt, sáng tạo và phù hợp với định hướng thương hiệu.
- Có khả năng thiết kế cơ bản (Canva, Photoshop hoặc các công cụ thiết kế).
- Có hiểu biết về xu hướng social media và digital marketing.
- Ưu tiên: Có kinh nghiệm quay/chụp và sản xuất nội dung video ngắn. Có kinh nghiệm tổ chức sự kiện, event, trang trí.
- Kỹ năng làm việc nhóm, chủ động và có tinh thần học hỏi.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_51, N'TP. Hồ Chí Minh', 1);
END

-- Job #052: QC/Tester (Intern/Trainee) (MebiSoft)
DECLARE @CId_52 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'MebiSoft');
IF @CId_52 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'QC/Tester (Intern/Trainee)' AND CompanyID = @CId_52)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'QC/Tester (Intern/Trainee)', N'MÔ TẢ CÔNG VIỆC:
- Phân tích và đọc hiểu các yêu cầu nghiệp vụ, tài liệu đặc tả; thực hiện kiểm thử cho các tính năng của hệ thống và các luồng tích hợp.
- Viết Test Case, Test Checklist cho các tính năng mới hoặc các màn hình UI. Thực hiện kiểm thử thủ công (Manual Test) trên Web/App: Kiểm tra giao diện, chức năng,...
- Log lỗi (Bug logging) lên hệ thống (Jira/Trello) đầy đủ thông tin, hình ảnh minh họa rõ ràng.
- Thực hiện Re-test các lỗi sau khi Dev đã sửa xong.
- Hỗ trợ team trong việc chuẩn bị dữ liệu test (Test Data).
- Kiểm thử API (Postman).
- Thực hiện các công việc khác theo phân công của Team Leader / Project Manager.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được tham gia các công việc thực tế của công ty.
- Môi trường năng động, cởi mở, khuyến khích học hỏi.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất theo quy định của công ty.
- Có hỗ trợ dấu mộc thực tập đối với sinh viên.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên tốt nghiệp chuyên ngành CNTT, Hệ thống thông tin, hoặc đã hoàn thành khóa đào tạo Tester chuyên nghiệp.
- Nắm vững lý thuyết kiểm thử cơ bản: Quy trình phát triển phần mềm, Vai trò của QC/Tester trong quy trình phát triển phần mềm, Bug Life Cycle, các kỹ thuật thiết kế Test Case cơ bản.
- Cẩn thận, tỉ mỉ, thích "vạch lá tìm sâu".
- Có khả năng viết tài liệu rõ ràng, mạch lạc (để Dev đọc bug là hiểu ngay).
- Có tư duy phản biện.
- Hiểu code, biết HTML/CSS/JavaScript rất hữu ích.
- Giao tiếp tốt với BA, Dev, chủ động trao đổi và phản hồi.
- Có khả năng đọc hiểu tài liệu kỹ thuật bằng tiếng Anh.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_52, N'TP. Hồ Chí Minh', 1);
END

-- Job #053: Nhân viên IoT (Intern) (MebiSoft)
DECLARE @CId_53 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'MebiSoft');
IF @CId_53 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên IoT (Intern)' AND CompanyID = @CId_53)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên IoT (Intern)', N'MÔ TẢ CÔNG VIỆC:
- Đi dây, lắp ráp tủ điều khiển các thiết bị điện.
- Test chức năng của tủ điện theo yêu cầu.
- Tham gia vào quá trình sản xuất bo mạch điện tử: Thiết kế, hàn mạch, kiểm tra đo đạc.
- Kết hợp với bộ phận R&D để nghiên cứu, phát triển các sản phẩm mới.
- Các công việc liên quan khác theo sự phân công của quản lý.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được tham gia các dự án thực tế của công ty.
- Môi trường năng động, cởi mở, khuyến khích học hỏi.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất theo quy định của công ty.
- Có hỗ trợ dấu mộc thực tập đối với sinh viên.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Đại học/Cao đẳng chuyên ngành Tự động hóa Công nghiệp, Điện - Điện tử, Cơ - Điện tử hoặc các chuyên ngành liên quan.
- Chấp nhận sinh viên năm cuối có thể làm việc fulltime.
- Có kinh nghiệm lắp ráp tủ điện, hiểu và sử dụng được các khí cụ điện cơ bản như MCCB, Contactor, Ro-le, v.v.
- Có kinh nghiệm lập trình MCU (STM32, PIC, ESP32,...).
- Có kiến thức tốt về điện tử cơ bản.
- Có kiến thức về các chuẩn giao tiếp: UART, RS232, RS485.
- Biết sử dụng phần mềm thiết kế PCB là một lợi thế.
- Có niềm đam mê với điện tử, có tinh thần chủ động tự giác học hỏi.
- Có khả năng đọc hiểu tài liệu chuyên ngành bằng Tiếng Anh.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_53, N'TP. Hồ Chí Minh', 1);
END

-- Job #054: Nhân viên Hành chính - Nhân sự (Intern/Trainee) (MebiSoft)
DECLARE @CId_54 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'MebiSoft');
IF @CId_54 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên Hành chính - Nhân sự (Intern/Trainee)' AND CompanyID = @CId_54)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên Hành chính - Nhân sự (Intern/Trainee)', N'MÔ TẢ CÔNG VIỆC:
- Quản lý văn phòng: Tiếp nhận, xử lý công văn, quản lý, bảo trì văn phòng, thiết bị, văn phòng phẩm, điện nước.
- Quản lý hồ sơ nhân sự, quyết định liên quan.
- Theo dõi chấm công, công tác phí, phép năm.
- Soạn thảo văn bản nhân sự, lưu trữ hồ sơ.
- Hỗ trợ các công việc khác thuộc phạm vi phòng HCNS.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Môi trường năng động, cởi mở, khuyến khích học hỏi.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất theo quy định của công ty.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Cao đẳng/ Đại học chuyên ngành Nhân sự, Luật hoặc các ngành liên quan.
- Có kinh nghiệm từ 03 đến 06 tháng.
- Sử dụng thành thạo các công cụ tin học văn phòng (Word, Excel).
- Cẩn thận, tỉ mỉ và có trách nhiệm với công việc.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_54, N'TP. Hồ Chí Minh', 1);
END

-- Job #055: Graphic Design (Intern) (MebiSoft)
DECLARE @CId_55 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'MebiSoft');
IF @CId_55 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Graphic Design (Intern)' AND CompanyID = @CId_55)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Graphic Design (Intern)', N'MÔ TẢ CÔNG VIỆC:
- Thiết kế các ấn phẩm truyền thông online (key visuals, social post, banner, cover, ads...) và offline (poster, standee, backdrop, brochure...) theo yêu cầu.
- Tham gia lên ý tưởng và thiết kế bộ nhận diện thương hiệu (Logo, Brand Identity, Brand Guidelines) cho các dự án.
- Phối hợp chặt chẽ với team Marketing/Content để hiện thực hóa ý tưởng thành hình ảnh trực quan, truyền tải đúng thông điệp.
- Quản lý chất lượng file thiết kế, đảm bảo chuẩn màu sắc và kích thước khi xuất file in ấn hoặc đăng tải digital.
- Tham gia các buổi review, tiếp thu feedback và chỉnh sửa thiết kế để đạt kết quả tốt nhất.
- Nghiên cứu các xu hướng thiết kế mới (design trends), công cụ hỗ trợ để nâng cao chất lượng sản phẩm.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Cơ hội tham gia dự án thực tế. Dần được giao ownership theo năng lực. Có lộ trình thăng tiến rõ ràng.
- Môi trường làm việc trẻ, năng động, khuyến khích sáng tạo và chia sẻ ý tưởng.
- Được hướng dẫn, đào tạo và hỗ trợ từ lead và các thành viên trong nhóm, phát triển nhanh kỹ năng UI/UX và tư duy sản phẩm. Review & feedback định kỳ, giúp bạn cải thiện kỹ năng.', N'YÊU CẦU ỨNG VIÊN:
- Trau chuốt từng chi tiết nhỏ (pixel-perfect), có tư duy giải quyết vấn đề qua hình ảnh.
- Học nhanh, thích nghi tốt, không ngại thử thách với các phong cách thiết kế khác nhau.
- Chủ động, có trách nhiệm trong công việc, tuân thủ deadline và có tinh thần cầu tiến. Tích cực, cởi mở đón nhận feedback thẳng thắn để hoàn thiện sản phẩm. Thích nghi được với sự hỗn loạn.
- Kĩ năng không bắt buộc (có là lợi thế): Có hiểu biết về Al và có thể ứng dụng trong quy trình thiết kế. Có kĩ năng edit video, biết sử dụng Capcut hoặc Pr. Ưu tiên có kinh nghiệm ở vị trí tương đương. Có niềm đam mê với tư duy hình ảnh và bố cục.
- Kỹ năng teamwork tốt, chủ động giao tiếp và làm rõ yêu cầu (brief) với các bộ phận liên quan trước khi thực hiện.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_55, N'TP. Hồ Chí Minh', 1);
END

-- Job #056: Data Scientist (Applied / Business-oriented) (Intern/Trainee) (MebiSoft)
DECLARE @CId_56 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'MebiSoft');
IF @CId_56 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Data Scientist (Applied / Business-oriented) (Intern/Trainee)' AND CompanyID = @CId_56)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Data Scientist (Applied / Business-oriented) (Intern/Trainee)', N'MÔ TẢ CÔNG VIỆC:
- Tham gia thu thập, tổ chức và chuẩn hóa dữ liệu từ nhiều nguồn khác nhau trong doanh nghiệp, phục vụ cho các hoạt động phân tích và ứng dụng AI.
- Hỗ trợ xử lý, phân tích và khai thác dữ liệu nhằm tìm ra insight phục vụ cho các quyết định kinh doanh, marketing và vận hành.
- Phối hợp cùng team AI/Engineering để: Chuẩn bị dữ liệu cho các bài toán Machine Learning / AI. Tham gia xây dựng hoặc hỗ trợ các hệ thống AI ứng dụng (chatbot, RAG nội bộ, ...).
- Làm quen với quy trình dữ liệu end-to-end: từ data source xử lý → phân tích → ứng dụng vào sản phẩm / hệ thống. (Lưu ý: Công việc sẽ được đào tạo và hướng dẫn theo lộ trình, không yêu cầu bạn phải làm độc lập ngay từ đầu).

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được tham gia các dự án thực tế, dữ liệu thật, bài toán thật.
- Môi trường năng động, cởi mở, khuyến khích học hỏi.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất theo quy định của công ty.
- Có hỗ trợ dấu mộc thực tập đối với sinh viên.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc mới tốt nghiệp các ngành: Khoa học Dữ liệu, Công nghệ Thông tin, Trí tuệ Nhân tạo, Toán – Tin, Hệ thống thông tin hoặc các ngành tương đương.
- Có tư duy tốt về dữ liệu, logic và giải quyết vấn đề.
- Có kiến thức nền tảng về Python và Pandas, NumPy, hoặc các thư viện xử lý dữ liệu.
- Có kiến thức cơ bản về SQL và làm việc với dữ liệu dạng bảng.
- Hiểu các khái niệm cốt lõi: Phân tích dữ liệu và tìm insight, Machine Learning. Có kiến thức/kinh nghiệm cơ bản dùng Machine Learning giải quyết bài toán phân tích.
- Có hiểu biết ở mức khái niệm về Data pipeline / Data Warehouse / BI.
- Có khả năng làm việc với dữ liệu lớn, dữ liệu không đồng nhất và dữ liệu nghiệp vụ.
- Có tinh thần học hỏi, sẵn sàng làm việc với dữ liệu doanh nghiệp thực tế, bài toán mở, không có đáp án sẵn.
- Có khả năng đọc hiểu tài liệu tiếng Anh là một lợi thế. Trung thực, có trách nhiệm và chủ động.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_56, N'TP. Hồ Chí Minh', 1);
END

-- Job #057: AI Engineer - Intern / Fresher (CV/NLP/LLM) (MebiSoft)
DECLARE @CId_57 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'MebiSoft');
IF @CId_57 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'AI Engineer - Intern / Fresher (CV/NLP/LLM)' AND CompanyID = @CId_57)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'AI Engineer - Intern / Fresher (CV/NLP/LLM)', N'MÔ TẢ CÔNG VIỆC:
- Tham gia nghiên cứu, phát triển và triển khai các mô hình AI theo yêu cầu dự án.
- Làm việc với dữ liệu thực tế (Ảnh, video, text, tài liệu doanh nghiệp).
- Thực hiện training, evaluation, tối ưu và triển khai mô hình.
- Phối hợp với team để tích hợp mô hình AI vào hệ thống sản phẩm.
- Viết tài liệu kỹ thuật cơ bản cho module/ mô hình đang phụ trách.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được tham gia các dự án thực tế của công ty.
- Môi trường năng động, cởi mở, khuyến khích học hỏi.
- Có lộ trình thăng tiến rõ ràng, được đánh giá hiệu suất.
- Có hỗ trợ dấu mộc thực tập đối với sinh viên.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc mới tốt nghiệp các ngành: Công nghệ Thông tin, Khoa học Máy tính, Trí tuệ Nhân tạo, Khoa học Dữ liệu hoặc các ngành tương đương.
- Có nền tảng về ngôn ngữ lập trình Python, C/C++ và tư duy lập trình tốt.
- Có khả năng đọc hiểu tài liệu kỹ thuật bằng tiếng Anh.
- Tinh thần học hỏi, chủ động và trách nhiệm với công việc.
- Có định hướng phát triển lâu dài trong lĩnh vực Trí tuệ Nhân tạo (AI).
- Có kiến thức cơ bản về ML/DL & Xử lý ảnh.
- Đã từng thực hiện các bài tập lớn hoặc dự án cá nhân liên quan đến: Detection/Segmentation/OCR là một điểm cộng.
- Có kinh nghiệm với một trong các framework: PyTorch/TensorFlow, biết sử dụng OpenCV là một lợi thế. Ưu tiên ứng viên có kinh nghiệm MLOps.
- Có kiến thức cơ bản về: ML/DL, NLP, Tokenization, Embedding, Transformer.
- Đã có kinh nghiệm với: LLMs, GPT, LLaMA,... và các mô hình mã nguồn mở khác, Prompt Engineering.
- Có tư duy hệ thống khi xây dựng Agent, RAG, Workflow AI.
- Đã từng thực hiện bài tập lớn/dự án cá nhân liên quan Chatbot, NLP, LLM là một điểm cộng.
- Có kinh nghiệm với các framework: HuggingFace, Transformers, LangChain/LlamaIndex,... là một lợi thế.
- 2.1. Yêu cầu đối với mảng Computer Vision', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_57, N'TP. Hồ Chí Minh', 1);
END

-- Job #058: AI ENGINEER INTERN (Công ty TNHH Lập trình & Công nghệ CyberSoft)
DECLARE @CId_58 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Lập trình & Công nghệ CyberSoft');
IF @CId_58 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'AI ENGINEER INTERN' AND CompanyID = @CId_58)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'AI ENGINEER INTERN', N'MÔ TẢ CÔNG VIỆC:
- Thời gian làm việc: T2 - T6: 8h30 - 17h30, T7: 9h00 - 12h00', N'YÊU CẦU ỨNG VIÊN:
- Địa điểm: Lầu 5, số 112 Cao Thắng, Phường 4, Quận 3, TP.HCM', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_58, N'TP. Hồ Chí Minh', 1);
END

-- Job #059: Thực tập sinh AI Engineer (Công ty TNHH Lập trình & Công nghệ CyberSoft)
DECLARE @CId_59 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Lập trình & Công nghệ CyberSoft');
IF @CId_59 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh AI Engineer' AND CompanyID = @CId_59)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh AI Engineer', N'MÔ TẢ CÔNG VIỆC:
- Nghiên cứu và áp dụng các thuật toán học máy trong dự án.
- Phân tích dữ liệu và xây dựng các mô hình dự đoán.
- Tối ưu hóa mô hình và kiểm tra độ chính xác của hệ thống.
- Nghiên cứu và xây dựng các mô hình Deep Learning tiên tiến.
- Xử lý dữ liệu đầu vào (ảnh, video, văn bản) để huấn luyện mô hình.
- Triển khai và kiểm thử các mô hình trong môi trường thực tế.
- Hỗ trợ viết báo cáo nghiên cứu và trình bày kết quả.
- Ứng dụng AI trong thực tiễn, bao gồm phân tích dữ liệu, tối ưu hóa quy trình, tự động hóa tác vụ.
- Thường xuyên cập nhật xu hướng mới trong lĩnh vực AI, Machine Learning, Data Science, Generative AI, Personalization, Automation.
- Các công việc phân công khác:
- Soạn các tài liệu liên quan đào tạo nội bộ.
- Hỗ trợ thu thập, soạn thảo và cập nhật các tài liệu nghiệp vụ.
- Hỗ trợ xây dựng, cập nhật và phát triển giáo trình, bài giảng, tài nguyên học tập và bài tập thực hành chuyên sâu về AI, bám sát xu hướng công nghệ mới nhất.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thực tập học hỏi kinh nghiệm thực tế.
- Được hỗ trợ xác nhận thực tập và đóng dấu báo cáo theo yêu cầu của nhà trường.
- Cơ hội làm việc cùng team.
- Môi trường làm việc trẻ trung và sáng tạo.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3, 4 hoặc mới tốt nghiệp các ngành CNTT, Khoa học máy tính, Hệ thống thông tin hoặc liên quan.
- Kiến thức nền tảng vững về Neural Networks, CNN, RNN, Transformer.
- Có kinh nghiệm làm việc với TensorFlow hoặc PyTorch.
- Hiểu biết cơ bản về Computer Vision hoặc Natural Language Processing là một lợi thế.
- Đam mê lĩnh vực AI/Deep Learning và muốn phát triển sâu hơn trong ngành này.
- Có tư duy logic, cẩn thận, chú ý chi tiết, thái độ lịch sự, lễ phép.
- Có khả năng đọc hiểu tài liệu tiếng Anh kỹ thuật ở mức cơ bản.
- Chủ động học hỏi, có tinh thần trách nhiệm, tử tế với đồng nghiệp trong công ty.
- Kỹ năng tư duy chiến lược, phân tích dữ liệu và quản lý dự án ở mức cơ bản.
- Kỹ năng giao tiếp và làm việc nhóm hiệu quả, sẵn sàng hỗ trợ đồng nghiệp trong quá trình làm việc.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_59, N'TP. Hồ Chí Minh', 1);
END

-- Job #060: SALE MARKETING INTERN (Công ty TNHH Lập trình & Công nghệ CyberSoft)
DECLARE @CId_60 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Lập trình & Công nghệ CyberSoft');
IF @CId_60 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SALE MARKETING INTERN' AND CompanyID = @CId_60)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SALE MARKETING INTERN', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ team tìm kiếm và tạo nguồn khách hàng tiềm năng qua các kênh online/offline (social, group, sự kiện/workshop…).
- Tư vấn thông tin cơ bản về sản phẩm/dịch vụ, sàng lọc nhu cầu và chuyển lead phù hợp cho team phụ trách.
- Hỗ trợ chăm sóc khách hàng: nhắc lịch, follow-up, cập nhật trạng thái khách trên file/CRM.
- Phối hợp cùng team triển khai hoạt động marketing tạo lead: đăng bài, seeding, viết nội dung ngắn cho social/email, hỗ trợ chuẩn bị landing/form.
- Hỗ trợ tổng hợp dữ liệu & báo cáo cơ bản: số lượng lead, tỉ lệ phản hồi, tỉ lệ chuyển đổi theo tuần.
- Thực hiện các công việc khác theo phân công của người hướng dẫn.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Hỗ trợ dấu mộc thực tập.
- Học hỏi và phát triển kỹ năng, tham gia trực tiếp vào các dự án của công ty.
- Cơ hội gắn bó lâu dài với công ty.
- Môi trường làm việc trẻ trung, năng động và sáng tạo.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên/năm cuối/mới tốt nghiệp ngành Marketing, Quản Trị Kinh Doanh, Kinh Tế hoặc liên quan (ưu tiên có thể làm việc fulltime). Thời gian thực tập ít nhất 3 tháng.
- Thái độ, giao tiếp tích cực, chủ động học hỏi.
- Biết dùng Google Sheet/Excel cơ bản là lợi thế.
- Có Laptop cá nhân.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_60, N'TP. Hồ Chí Minh', 1);
END

-- Job #061: INTERN TESTER (Công ty TNHH Lập trình & Công nghệ CyberSoft)
DECLARE @CId_61 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Lập trình & Công nghệ CyberSoft');
IF @CId_61 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'INTERN TESTER' AND CompanyID = @CId_61)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'INTERN TESTER', N'MÔ TẢ CÔNG VIỆC:
- Kiểm thử & Xác thực
- Viết test case và thực hiện kiểm thử thủ công (manual testing).
- Ghi nhận, theo dõi và cập nhật trạng thái lỗi trên công cụ quản lý lỗi (Jira).
- Hỗ trợ kiểm tra lại (re-test) và regression test sau khi lỗi được sửa.
- Tự động hóa kiểm thử
- Viết script tự động hóa cho các kịch bản regression và acceptance test đơn giản.
- Hỗ trợ thu thập kết quả test và báo cáo số liệu chất lượng cơ bản.
- Công cụ & Hỗ trợ kỹ thuật
- Hỗ trợ tạo dữ liệu kiểm thử (test data).
- Học cách sử dụng các công cụ hỗ trợ kiểm thử, log, và xác thực triển khai.
- Tham gia xây dựng báo cáo, dashboard đơn giản (số lượng test case, số lỗi, trạng thái test).
- Triển khai & Phát hành
- Tham gia quan sát và hỗ trợ kiểm tra sau triển khai (post-release validation).
- Các công việc phân công khác:
- Soạn các tài liệu liên quan đào tạo nội bộ cho Tester.
- Hỗ trợ thu thập, soạn thảo và cập nhật các tài liệu nghiệp vụ.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thực tập học hỏi kinh nghiệm thực tế.
- Được hỗ trợ xác nhận thực tập và đóng dấu báo cáo theo yêu cầu của nhà trường.
- Cơ hội làm việc cùng team.
- Môi trường làm việc trẻ trung và sáng tạo.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3, 4 hoặc mới tốt nghiệp các ngành CNTT, Khoa học máy tính, Hệ thống thông tin hoặc liên quan.
- Hiểu biết cơ bản về quy trình phát triển phần mềm (SDLC) và kiểm thử phần mềm (STLC).
- Có kiến thức về manual testing, automation testing (Playwright, JavaScript hoặc tương đương).
- Biết sử dụng Git, Jira.
- Có tư duy logic, cẩn thận, chú ý chi tiết.
- Có khả năng đọc hiểu tài liệu tiếng Anh kỹ thuật ở mức cơ bản.
- Chủ động học hỏi, có tinh thần trách nhiệm.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_61, N'TP. Hồ Chí Minh', 1);
END

-- Job #062: INTERN FULLSTACK JS (Công ty TNHH Lập trình & Công nghệ CyberSoft)
DECLARE @CId_62 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Lập trình & Công nghệ CyberSoft');
IF @CId_62 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'INTERN FULLSTACK JS' AND CompanyID = @CId_62)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'INTERN FULLSTACK JS', N'MÔ TẢ CÔNG VIỆC:
- Phát triển và triển khai giao diện người dùng bằng các công nghệ front-end hiện đại.
- Xử lý sự cố và khắc phục các vấn đề của người dùng.
- Thiết kế, phát triển và bảo trì các API backend ổn định để hỗ trợ chức năng của ứng dụng.
- Phân tích lỗi hệ thống, xác định nguyên nhân gốc rễ và triển khai các giải pháp hiệu quả.
- Phối hợp với các bên liên quan để làm rõ yêu cầu dự án và đề xuất các cải tiến.
- Chuẩn bị và duy trì tài liệu kỹ thuật đầy đủ.
- Nắm vững và thể hiện hiểu biết chuyên sâu về các hệ thống và công nghệ liên quan.
- Thực hiện các nhiệm vụ và trách nhiệm bổ sung khi cần để hỗ trợ mục tiêu chung của đội nhóm.
- Các công việc phân công khác:
- Soạn các tài liệu liên quan đào tạo nội bộ cho developer.
- Hỗ trợ thu thập, soạn thảo và cập nhật các tài liệu nghiệp vụ.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thực tập học hỏi kinh nghiệm thực tế.
- Được hỗ trợ xác nhận thực tập và đóng dấu báo cáo theo yêu cầu của nhà trường.
- Cơ hội làm việc cùng team.
- Môi trường làm việc trẻ trung và sáng tạo.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3, 4 hoặc mới tốt nghiệp các ngành CNTT, Khoa học máy tính, Hệ thống thông tin hoặc liên quan.
- Thành thạo JavaScript (ES6+), Node.js, React.js, Next.js và NestJS.
- Kiến thức về phát triển front-end, bao gồm CSS và Bootstrap, Tailwind CSS.
- Chuyên môn vững trong thiết kế và tích hợp RESTful APIs, làm việc với các hệ quản trị cơ sở dữ liệu quan hệ như MS SQL, MySQL và PostgreSQL.
- Hiểu biết tốt về Lập trình Hướng đối tượng (OOP), các design pattern và kiến trúc phần mềm có khả năng mở rộng.
- Có tư duy logic, cẩn thận, chú ý chi tiết.
- Có khả năng đọc hiểu tài liệu tiếng Anh kỹ thuật ở mức cơ bản.
- Chủ động học hỏi, có tinh thần trách nhiệm.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_62, N'TP. Hồ Chí Minh', 1);
END

-- Job #063: INTERN FULLSTACK .NET (Công ty TNHH Lập trình & Công nghệ CyberSoft)
DECLARE @CId_63 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Lập trình & Công nghệ CyberSoft');
IF @CId_63 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'INTERN FULLSTACK .NET' AND CompanyID = @CId_63)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'INTERN FULLSTACK .NET', N'MÔ TẢ CÔNG VIỆC:
- Phát triển và triển khai giao diện người dùng bằng các công nghệ front-end hiện đại.
- Xử lý sự cố và khắc phục các vấn đề của người dùng.
- Thiết kế, phát triển và bảo trì các API backend ổn định để hỗ trợ chức năng của ứng dụng.
- Phân tích lỗi hệ thống, xác định nguyên nhân gốc rễ và triển khai các giải pháp hiệu quả.
- Phối hợp với các bên liên quan để làm rõ yêu cầu dự án và đề xuất các cải tiến.
- Chuẩn bị và duy trì tài liệu kỹ thuật đầy đủ.
- Nắm vững và thể hiện hiểu biết chuyên sâu về các hệ thống và công nghệ liên quan.
- Thực hiện các nhiệm vụ và trách nhiệm bổ sung khi cần để hỗ trợ mục tiêu chung của đội nhóm.
- Các công việc phân công khác:
- Soạn các tài liệu liên quan đào tạo nội bộ cho developer.
- Hỗ trợ thu thập, soạn thảo và cập nhật các tài liệu nghiệp vụ.
- Hướng dẫn học viên hoàn thiện CV theo form chuẩn, theo dõi tiến độ apply và hỗ trợ kết nối với nhà tuyển dụng.
- Tìm kiếm và kết nối doanh nghiệp có nhu cầu tuyển dụng, tiến tới ký kết hợp tác (MOU).
- Hỗ trợ học viên ôn tập kiến thức, luyện kỹ năng phỏng vấn, chuẩn bị sẵn sàng cho thị trường tuyển dụng.
- Tổ chức các hoạt động ngoại khóa: Workshop chuyên đề, Company Tour, giao lưu với doanh nghiệp.
- Tổng hợp phản hồi, giải đáp thắc mắc học viên, chăm sóc và duy trì sự hài lòng của học viên.
- Thực hiện các hoạt động chăm sóc học viên: mừng sinh nhật, upsale khoá học, vinh danh học viên nổi bật, hỗ trợ phản hồi Google Maps và fanpage.
- Tuyển dụng các vị trí theo yêu cầu của quản lý.
- Phối hợp các công việc liên quan đến Nhân sự theo chỉ đạo từ quản lý.
- Báo cáo công việc hàng tuần cho bộ phận Nhân sự.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thực tập học hỏi kinh nghiệm thực tế.
- Được hỗ trợ xác nhận thực tập và đóng dấu báo cáo theo yêu cầu của nhà trường.
- Cơ hội làm việc cùng team.
- Môi trường làm việc trẻ trung và sáng tạo.
- 6. THỰC TẬP SINH NHÂN SỰ
- Địa điểm: 112 Cao Thắng, Phường Bàn Cờ, TP.HCM
- Được đóng dấu xác nhận thực tập sau khi hoàn thành kỳ thực tập.
- Không yêu cầu kinh nghiệm – sẽ được đào tạo từ đầu.
- Môi trường làm việc năng động, sáng tạo, đồng nghiệp thân thiện.
- Có cơ hội được đánh giá để trở thành nhân viên chính thức sau thời gian thực tập.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3, 4 hoặc mới tốt nghiệp các ngành CNTT, Khoa học máy tính, Hệ thống thông tin hoặc liên quan.
- Thành thạo C#, .NET , Entity Framework, Web API.
- Kiến thức về phát triển front-end, bao gồm CSS và Bootstrap, Tailwind CSS.
- Chuyên môn vững trong thiết kế và tích hợp RESTful APIs, làm việc với các hệ quản trị cơ sở dữ liệu quan hệ như MS SQL, MySQL và PostgreSQL.
- Hiểu biết tốt về Lập trình Hướng đối tượng (OOP), các design pattern và kiến trúc phần mềm có khả năng mở rộng.
- Có tư duy logic, cẩn thận, chú ý chi tiết.
- Có khả năng đọc hiểu tài liệu tiếng Anh kỹ thuật ở mức cơ bản.
- Chủ động học hỏi, có tinh thần trách nhiệm.
- Giao tiếp tốt, linh hoạt và có tinh thần trách nhiệm cao.
- Chủ động trong việc tìm kiếm, tổng hợp thông tin.
- Có đam mê hoặc quan tâm đến lĩnh vực giáo dục – đào tạo.
- Sử dụng thành thạo tin học văn phòng (Google Docs, Sheets,...).
- Có laptop cá nhân.
- Biết tiếng Anh là một lợi thế.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_63, N'TP. Hồ Chí Minh', 1);
END

-- Job #064: IT Helpdesk (01 nhân sự) (Payoo)
DECLARE @CId_64 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Payoo');
IF @CId_64 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'IT Helpdesk (01 nhân sự)' AND CompanyID = @CId_64)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'IT Helpdesk (01 nhân sự)', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ người dùng cuối sử dụng hệ thống, phần mềm và thiết bị CNTT.
- Xử lý sự cố kỹ thuật liên quan đến phần cứng, phần mềm, mạng nội bộ và các vấn đề phát sinh của bộ phận.
- Cài đặt, cấu hình và bảo trì các thiết bị công nghệ.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Cao đẳng/Đại học ngành CNTT hoặc liên quan.
- Kiến thức cơ bản về mạng, phần cứng, hệ điều hành (Windows/Linux) và MS Office.
- Kỹ năng giao tiếp, làm việc nhóm và giải quyết vấn đề tốt.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_64, N'TP. Hồ Chí Minh', 1);
END

-- Job #065: QC Tester (Mobile App) (Payoo)
DECLARE @CId_65 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Payoo');
IF @CId_65 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'QC Tester (Mobile App)' AND CompanyID = @CId_65)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'QC Tester (Mobile App)', N'MÔ TẢ CÔNG VIỆC:
- Nghiên cứu tài liệu yêu cầu (BizSpecs, Wireframe, Prototype...) để nắm bắt tổng quát phần mềm.
- Xây dựng, cập nhật và chuẩn bị dữ liệu cho testcase/checklist.
- Thực hiện kiểm chứng (Functional, Regression, Integration testing...) và quản lý lỗi (bug).
- Hỗ trợ deploy build/patch lên server và đóng góp ý kiến cải tiến sản phẩm.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Cao đẳng/Đại học ngành CNTT.
- Hiểu biết về PHP, .NET, SQL; có kiến thức về thanh toán trực tuyến là lợi thế.
- Có nền tảng kiểm tra ứng dụng Web/Windows; tư duy logic và khả năng đọc tài liệu phân tích.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_65, N'TP. Hồ Chí Minh', 1);
END

-- Job #066: Nhân Viên / Thực Tập Sinh Phát Triển Kinh Doanh (Payoo)
DECLARE @CId_66 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Payoo');
IF @CId_66 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân Viên / Thực Tập Sinh Phát Triển Kinh Doanh' AND CompanyID = @CId_66)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân Viên / Thực Tập Sinh Phát Triển Kinh Doanh', N'MÔ TẢ CÔNG VIỆC:
- Tìm kiếm, duy trì và phát triển mối quan hệ với các đối tác doanh nghiệp cho các giải pháp thanh toán của Payoo.
- Tham gia xây dựng hợp đồng, phụ lục và các tài liệu liên quan đến đối tác.
- Nghiên cứu, đề xuất kế hoạch phát triển sản phẩm dịch vụ mới.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3, 4 hoặc đã tốt nghiệp các ngành Kinh tế, QTKD, CNTT....
- Khả năng giao tiếp, thuyết phục và thuyết trình tốt.
- Tiếng Anh trình độ B trở lên và thành thạo MS Office.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_66, N'TP. Hồ Chí Minh', 1);
END

-- Job #067: Thực tập sinh Fullstack (Fullstack Developer Intern) (QUAPP INC.)
DECLARE @CId_67 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'QUAPP INC.');
IF @CId_67 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Fullstack (Fullstack Developer Intern)' AND CompanyID = @CId_67)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Fullstack (Fullstack Developer Intern)', N'MÔ TẢ CÔNG VIỆC:
- Phát triển các tính năng mới cho Web Application (Frontend & Backend).
- Tham gia thiết kế cơ sở dữ liệu và tối ưu hóa hiệu suất hệ thống.
- Phối hợp cùng đội ngũ Product để đưa ra các giải pháp kỹ thuật tối ưu.
- Viết code sạch (Clean Code), dễ bảo trì và thực hiện Unit Test.', N'YÊU CẦU ỨNG VIÊN:
- Nền tảng: Sinh viên năm 3, 4 hoặc mới tốt nghiệp chuyên ngành CNTT, Khoa học máy tính hoặc tương đương.
- Tư duy: Nắm vững cấu trúc dữ liệu, giải thuật và lập trình hướng đối tượng (OOP).
- Kỹ thuật: Có kiến thức cơ bản về một trong các stack (NodeJS/Python/Java/Go cho Backend; React/Vue/Next.js cho Frontend).
- Ngoại ngữ: Đọc hiểu tài liệu chuyên ngành bằng tiếng Anh. Ưu tiên ứng viên biết tiếng Nhật.
- Điểm cộng đặc biệt: Từng đạt giải tại ICPC, OLP Tin học, PROCON hoặc các cuộc thi lập trình thi đấu.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_67, N'TP. Hồ Chí Minh', 1);
END

-- Job #068: Thực tập sinh Phát triển kinh doanh (Business Development Intern - BD) (QUAPP INC.)
DECLARE @CId_68 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'QUAPP INC.');
IF @CId_68 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Phát triển kinh doanh (Business Development Intern - BD)' AND CompanyID = @CId_68)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Phát triển kinh doanh (Business Development Intern - BD)', N'MÔ TẢ CÔNG VIỆC:
- Nghiên cứu thị trường, tìm kiếm và tiếp cận các khách hàng tiềm năng trong lĩnh vực công nghệ/phần mềm.
- Hỗ trợ xây dựng tài liệu giới thiệu sản phẩm (Pitch deck), đề xuất giải pháp kỹ thuật phù hợp với nhu cầu khách hàng.
- Tham gia các buổi họp tư vấn và đàm phán cùng các cấp quản lý.
- Phối hợp với bộ phận kỹ thuật để hiểu rõ năng lực sản phẩm và truyền tải giá trị đến khách hàng.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được đào tạo bài bản bởi các chuyên gia giàu kinh nghiệm (Mentorship).
- Làm việc trong môi trường đề cao tư duy logic và sự sáng tạo.
- Cơ hội trở thành nhân viên chính thức sau kỳ thực tập.
- Hỗ trợ chi phí thực tập và các phúc lợi khác của công ty.', N'YÊU CẦU ỨNG VIÊN:
- Nền tảng: Sinh viên chuyên ngành CNTT hoặc các ngành kỹ thuật nhưng có đam mê về kinh doanh/tư vấn giải pháp.
- Tư duy: Có khả năng logic tốt, nhanh nhạy với các con số và xu hướng công nghệ mới.
- Ngoại ngữ: Thành thạo tiếng Anh hoặc tiếng Nhật (đặc biệt ưu tiên để làm việc với đối tác quốc tế).
- Điểm cộng đặc biệt: Có thành tích cao trong các cuộc thi giải thuật hoặc Capture The Intruder (CTF) là một lợi thế lớn khi tư vấn các giải pháp về an toàn thông tin/hệ thống.
- Kỹ năng: Giao tiếp tốt, thuyết trình tự tin. Khả năng giải quyết vấn đề dựa trên dữ liệu.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_68, N'TP. Hồ Chí Minh', 1);
END

-- Job #069: Thực tập sinh Marketing (Công ty Cổ phần PCL Én Việt)
DECLARE @CId_69 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần PCL Én Việt');
IF @CId_69 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Marketing' AND CompanyID = @CId_69)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Marketing', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ xây dựng nội dung TikTok, Facebook, Shopee ; viết content quảng cáo sản phẩm trà thảo dược & nấm ; tham gia lên ý tưởng chiến dịch truyền thông và phân tích xu hướng thị trường.
- Quy trình công việc: Nghiên cứu sản phẩm & khách hàng -> Lên ý tưởng nội dung -> Sản xuất nội dung -> Đăng tải & theo dõi hiệu quả -> Tối ưu nội dung.', N'YÊU CẦU ỨNG VIÊN:
- Chuyên ngành Marketing/Truyền thông , có tư duy sáng tạo , biết sử dụng Canva, CapCut là lợi thế.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_69, N'TP. Hồ Chí Minh', 1);
END

-- Job #070: Thực tập sinh Kinh doanh (Công ty Cổ phần PCL Én Việt)
DECLARE @CId_70 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần PCL Én Việt');
IF @CId_70 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Kinh doanh' AND CompanyID = @CId_70)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Kinh doanh', N'MÔ TẢ CÔNG VIỆC:
- Tìm kiếm khách hàng tiềm năng , tư vấn sản phẩm , hỗ trợ chốt đơn và chăm sóc khách hàng.
- Quy trình công việc: Tìm kiếm data khách hàng -> Tiếp cận -> Tư vấn & giới thiệu sản phẩm -> Chốt đơn -> Chăm sóc sau bán.', N'YÊU CẦU ỨNG VIÊN:
- Kỹ năng giao tiếp tốt , chủ động, chịu khó , có định hướng kinh doanh.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_70, N'TP. Hồ Chí Minh', 1);
END

-- Job #071: Thực tập sinh Xuất nhập khẩu (Công ty Cổ phần PCL Én Việt)
DECLARE @CId_71 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần PCL Én Việt');
IF @CId_71 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Xuất nhập khẩu' AND CompanyID = @CId_71)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Xuất nhập khẩu', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ chuẩn bị chứng từ xuất khẩu , làm việc với đối tác quốc tế , theo dõi đơn hàng.
- Quy trình công việc: Nhận yêu cầu đơn hàng -> Chuẩn bị chứng từ -> Làm việc với forwarder -> Theo dõi vận chuyển -> Hoàn tất hồ sơ.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên ngành Logistics/XNK , Tiếng Anh cơ bản , cẩn thận, chi tiết.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_71, N'TP. Hồ Chí Minh', 1);
END

-- Job #072: Thực tập sinh R&D (Nấm & Thảo dược) (Công ty Cổ phần PCL Én Việt)
DECLARE @CId_72 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần PCL Én Việt');
IF @CId_72 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh R&D (Nấm & Thảo dược)' AND CompanyID = @CId_72)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh R&D (Nấm & Thảo dược)', N'MÔ TẢ CÔNG VIỆC:
- Nghiên cứu sản phẩm mới , thử nghiệm công thức , đánh giá chất lượng sản phẩm.
- Quy trình công việc: Nghiên cứu tài liệu -> Đề xuất công thức -> Thử nghiệm -> Đánh giá & cải tiến -> Hoàn thiện sản phẩm.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên ngành Công nghệ sinh học / Thực phẩm , đam mê nghiên cứu , tư duy khoa học.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_72, N'TP. Hồ Chí Minh', 1);
END

-- Job #073: Thực tập sinh Nông nghiệp (Cây trồng) (Công ty Cổ phần PCL Én Việt)
DECLARE @CId_73 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần PCL Én Việt');
IF @CId_73 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Nông nghiệp (Cây trồng)' AND CompanyID = @CId_73)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Nông nghiệp (Cây trồng)', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ trồng và chăm sóc nấm và cây dược liệu , theo dõi sinh trưởng , thu hoạch và bảo quản.
- Quy trình công việc: Chuẩn bị đất & giống -> Trồng -> Chăm sóc -> Theo dõi -> Thu hoạch.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên ngành Nông nghiệp , yêu thích thiên nhiên.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_73, N'TP. Hồ Chí Minh', 1);
END

-- Job #074: Thực tập sinh Sản xuất (Công ty Cổ phần PCL Én Việt)
DECLARE @CId_74 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần PCL Én Việt');
IF @CId_74 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Sản xuất' AND CompanyID = @CId_74)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Sản xuất', N'MÔ TẢ CÔNG VIỆC:
- Tham gia quy trình sản xuất nấm và trà thảo mộc , đóng gói sản phẩm , kiểm tra chất lượng.
- Quy trình công việc: Chuẩn bị nguyên liệu -> Sơ chế -> Sản xuất -> Đóng gói -> Kiểm tra chất lượng.', N'YÊU CẦU ỨNG VIÊN:
- Chịu khó , cẩn thận.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_74, N'TP. Hồ Chí Minh', 1);
END

-- Job #075: Lập trình viên Java / .NET (Fresher) (Công ty Cổ phần Fujinet Systems)
DECLARE @CId_75 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Fujinet Systems');
IF @CId_75 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Lập trình viên Java / .NET (Fresher)' AND CompanyID = @CId_75)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Lập trình viên Java / .NET (Fresher)', N'MÔ TẢ CÔNG VIỆC:
- Tham gia trực tiếp vào các dự án phát triển phần mềm theo hình thức Outsourcing cho các đối tác Nhật Bản.
- Thực hiện lập trình, kiểm thử sản phẩm theo yêu cầu cụ thể của từng dự án.
- Tham gia các khóa đào tạo chuyên môn và quy trình làm việc trong suốt thời gian thử việc.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Xét tăng lương định kỳ 6 tháng một lần.
- Thưởng tháng 13 và các khoản thưởng vào dịp lễ, Tết, sinh nhật.
- Phụ cấp đi lại dựa trên khoảng cách từ nhà đến công ty.
- Đào tạo và phát triển:
- Được tham gia khóa đào tạo tân tuyển để làm quen môi trường và trang bị kỹ năng chuyên môn.
- Miễn phí các khóa đào tạo kỹ năng mềm và công nghệ mới tại công ty.
- Học tiếng Nhật miễn phí (trình độ N5 đến N1) ngay trong giờ hành chính và nhận phụ cấp sau khi đạt bằng cấp.
- Chăm sóc sức khỏe và đời sống:
- Khám sức khỏe định kỳ một lần mỗi năm.
- Tham gia du lịch công ty hàng năm.
- Chế độ làm việc tại nhà (WFH) linh động hơn 50 ngày trong một năm.
- Cơ hội làm việc tại Nhật Bản (Onsite FUJINET JAPAN) dành cho ứng viên sử dụng được tiếng Nhật.
- Thời gian thử việc
- Tối đa 2 tháng.', N'YÊU CẦU ỨNG VIÊN:
- Trình độ: Tốt nghiệp Đại học, Cao đẳng chuyên ngành Công nghệ thông tin hoặc các ngành kỹ thuật liên quan.
- Kiến thức chuyên môn (Đáp ứng một trong hai hướng):
- Hướng Java: Java Core, JSP Servlet, Struts, Spring MVC, Spring Boot.
- Hướng .NET: ASP.NET, MVC, Entity Framework, LINQ, C# .NET, VB.NET.
- Kỹ năng bổ trợ:
- Đã có kinh nghiệm làm việc với HTML, CSS, Javascript, JQuery, Bootstrap.
- Có kiến thức cơ bản về ít nhất một hệ quản trị cơ sở dữ liệu như SQL Server, MySQL, Oracle.
- Có khả năng đọc hiểu nhanh các tài liệu kỹ thuật bằng tiếng Anh.
- Thái độ: Nhanh nhẹn, có tinh thần tự học hỏi, trách nhiệm cao, trung thực và cẩn thận trong công việc.
- Ưu tiên ứng viên
- Có khả năng giao tiếp hoặc chứng chỉ tiếng Nhật.
- Có kiến thức về các Frontend Framework như Angular, React, Vue.js.
- Biết sử dụng các công cụ quản lý mã nguồn như Git, SVN.', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_75, N'TP. Hồ Chí Minh', 1);
END

-- Job #076: VỊ TRÍ: JAVA BACK-END DEVELOPER INTERN (Công ty Cổ phần R2S)
DECLARE @CId_76 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần R2S');
IF @CId_76 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'VỊ TRÍ: JAVA BACK-END DEVELOPER INTERN' AND CompanyID = @CId_76)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'VỊ TRÍ: JAVA BACK-END DEVELOPER INTERN', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phát triển các dự án phần mềm thực tế tại R2S sử dụng ngôn ngữ Java.
- Xây dựng và tối ưu hóa các dịch vụ hệ thống (Back-end) dựa trên nền tảng Spring Boot.
- Thiết kế và triển khai các API theo chuẩn Restful API.
- Làm việc với hệ quản trị cơ sở dữ liệu và thực hiện truy vấn, quản lý dữ liệu hiệu quả.', N'YÊU CẦU ỨNG VIÊN:
- Nắm vững kiến thức nền tảng: OOP, cấu trúc dữ liệu và thuật toán.
- Có kiến thức tốt về lập trình Java và Framework Spring Boot.
- Hiểu biết về Restful API, ORM và Hibernate/JPA.
- Đã từng làm việc với ít nhất một hệ quản trị cơ sở dữ liệu (SQL Server, MySQL, Oracle...).', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_76, N'TP. Hồ Chí Minh', 1);
END

-- Job #077: VỊ TRÍ: WEB FRONT-END (REACTJS) DEVELOPER INTERN (Công ty Cổ phần R2S)
DECLARE @CId_77 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần R2S');
IF @CId_77 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'VỊ TRÍ: WEB FRONT-END (REACTJS) DEVELOPER INTERN' AND CompanyID = @CId_77)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'VỊ TRÍ: WEB FRONT-END (REACTJS) DEVELOPER INTERN', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phát triển giao diện người dùng (Front-end) cho các dự án Web sử dụng ReactJS.
- Chuyển đổi các bản thiết kế thành mã nguồn HTML/CSS/JS đảm bảo tính tương tác cao.
- Quản lý mã nguồn dự án thông qua Git.', N'YÊU CẦU ỨNG VIÊN:
- Hiểu biết vững chắc về HTML5, CSS3 và JavaScript.
- Có kiến thức thực hành tốt với thư viện ReactJS.
- Thành thạo trong việc sử dụng công cụ quản lý source code (Git).', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_77, N'TP. Hồ Chí Minh', 1);
END

-- Job #078: Giáo viên Part-time / Giáo viên Cộng tác STEM (Học viện Sáng tạo Công nghệ TEKY)
DECLARE @CId_78 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Học viện Sáng tạo Công nghệ TEKY');
IF @CId_78 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Giáo viên Part-time / Giáo viên Cộng tác STEM' AND CompanyID = @CId_78)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Giáo viên Part-time / Giáo viên Cộng tác STEM', N'MÔ TẢ CÔNG VIỆC:
- Tham gia giảng dạy theo chuyên môn tại các cơ sở học viện TEKY và Trường học
- Báo cáo quá trình giảng dạy, trực tiếp đánh giá khả năng tiếp thu của học sinh, kết quả học tập cuối cùng cho phụ huynh.
- Có Trách nhiệm tham gia tư vấn về bộ môn học cho phụ huynh; Xây dựng và phát triển quan hệ với phụ huynh nhằm duy trì việc học của học sinh tại học viện.
- Tham gia các hoạt động sự kiện ngày hội trải nghiệm công nghệ, workshop cho phụ huynh, học sinh.
- Thực hiện các yêu cầu khác của Khối đào tạo chuyên môn
- Địa điểm làm việc: Tất cả các Quận/Huyện tại Hà Nội/Hồ Chí Minh/Hải Phòng/Bình Dương

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thu nhập trung bình từ 2.000.000 – 7.000.000đ/tháng (tuỳ bậc năng lực và thời gian tham gia giảng dạy)
- Công việc lành mạnh, văn hoá doanh nghiệp giàu bản sắc
- Cơ hội làm việc trực tiếp tham gia các dự án giáo dục mang tính quốc tế cao, có sự tham gia của các doanh nghiệp hàng đầu về giáo dục và công nghệ tại Mĩ, Hàn Quốc, Nhật Bản …
- Thường xuyên tham gia các buổi đào tạo kỹ năng chuyên môn và kiến thức sư phạm, công nghệ hàng tháng.
- Được làm việc trong môi trường Giáo dục năng động, chuyên nghiệp, cơ sở vật chất hiện đại.
- Cơ chế đặc biệt khi hoàn thành nhiệm vụ.', N'YÊU CẦU ỨNG VIÊN:
- Đang là sinh viên đang theo học khoa CNTT, Điện tử – tự động, Mỹ thuật, Tự động hoá, Sư phạm kỹ thuật,… của các trường cao đẳng, đại học liên quan.
- Hoặc tốt nghiệp Đại học chuyên ngành Sư phạm, khoa công nghệ thông tin.
- Hoặc đang làm việc tại các công ty Truyền thông, Công nghệ thông tin.
- Hoặc đang là giảng viên giảng dạy tại các trường cấp 1, cấp 2 bộ môn Tin học, Công nghệ thông tin.
- Kinh nghiệm ưu tiên: Ít nhất từ 06 tháng trong lĩnh vực giáo dục ở vị trí tương đương. Sinh viên mới tốt nghiệp sẽ có cơ hội đào tạo để nâng cao kiến thức và kỹ năng đứng lớp thực tế.
- Kỹ năng giao tiếp tốt, năng động
- Trung thực, nhiệt tình, sáng tạo, yêu nghề, tâm huyết và muốn phát triển trong lĩnh vực giáo dục.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_78, N'TP. Hồ Chí Minh', 1);
END

-- Job #079: Cộng tác viên Vận hành lớp học (Học viện Sáng tạo Công nghệ TEKY)
DECLARE @CId_79 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Học viện Sáng tạo Công nghệ TEKY');
IF @CId_79 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Cộng tác viên Vận hành lớp học' AND CompanyID = @CId_79)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Cộng tác viên Vận hành lớp học', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ tổ chức, sắp xếp lịch học, lịch giảng dạy của các học viên, giảng viên.
- Quản lý thời gian và theo dõi tình hình chất lượng vận hành lớp học; xử lý các vấn đề phát sinh.
- Thực hiện công tác chăm sóc phụ huynh: tiếp nhận, trao đổi thông tin; Phản hồi câu hỏi, yêu cầu hoăc các vấn đề từ Học sinh, Phụ huynh.
- Chuẩn bị tài liệu học tập và cơ sở vật chất cần thiết cho lớp học.
- Quản lý kho thiết bị học tập. Gửi tình hình học tập của học sinh cho phụ huynh theo định kì.
- Làm việc theo ca: Sáng, chiều hoặc tối (tùy vào lịch học thực tế)

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Lương hỗ trợ: 20,000đ/giờ, trung bình 3 – 4 triệu/tháng
- Được tham gia Team building theo Quý, thường xuyên tham gia các buổi đào tạo kĩ năng chuyên môn và bổ sung kỹ năng mềm.
- Được làm việc trong môi trường Giáo dục năng động, chuyên nghiệp, cơ sở vật chất hiện đại.
- Cơ hội làm việc trực tiếp tham gia các dự án giáo dục mang tính quốc tế cao, có sự tham gia của các doanh nghiệp hàng đầu về giáo dục và công nghệ tại Mĩ, Hàn Quốc, Nhật Bản …
- Được đào tạo về tư duy quản lý, sáng tạo, phát triển năng lực liên quan
- Có cơ hội trở thành nhân viên chính thức sau 3 – 6 tháng đối với các bạn sinh viên năm cuối.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên đang theo học các trường Đại học, Cao Đẳng, Trung Cấp,… chuyên ngành kinh tế, sư phạm, quản trị nguồn nhân lực, công nghệ thông tin, luật,..hoặc các nghành nghê liên quan.
- Nhanh nhẹn, sử dụng máy tính tốt.
- Giao tiếp linh hoạt, chăm chỉ, cầu tiến.
- Có kinh nghiệm làm trong môi trường giáo dục là lợi thế
- Có Laptop cá nhân, làm được cuối tuần.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_79, N'TP. Hồ Chí Minh', 1);
END

-- Job #080: Thực tập sinh Kinh doanh (Sales Intern) (Học viện Sáng tạo Công nghệ TEKY)
DECLARE @CId_80 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Học viện Sáng tạo Công nghệ TEKY');
IF @CId_80 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Kinh doanh (Sales Intern)' AND CompanyID = @CId_80)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Kinh doanh (Sales Intern)', N'MÔ TẢ CÔNG VIỆC:
- Tiếp nhận, xử lý danh sách khách hàng từ công ty. Gọi điện giới thiệu và tư vấn cho khách hàng về tiềm năng của sản phẩm.
- Thuyết phục khách hàng là các phụ huynh đăng ký tham gia trải nghiệm các sản phẩm, khóa học dành cho trẻ em của Công ty.
- Chủ động mở rộng thêm tệp khách hàng thông qua các kênh khác nhau, hỗ trợ tổ chức sự kiện tạo nguồn data, tìm kiếm data trên các trang mạng xã hội (Được cung cấp công cụ)
- Tham gia các hoạt động sự kiện trong và ngoài trung tâm.
- Các công việc khác theo yêu cầu của ban lãnh đạo.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mức lương nhận theo tỷ lệ hoàn thành công việc:
- Lương ca 1: 3.000.000đ/tháng
- Lương ca 2: 6.000.000đ/tháng
- Được phân bổ làm việc tại cơ sở gần nhất
- Ký hợp đồng dịch vụ cộng tác viên, cơ hội đánh giá lên vị trí nhân viên chính thức sau khi tốt nghiệp hoặc tối thiểu 6 tháng làm việc tại vị trí
- Được hỗ trợ ký xác nhận quá trình thực tập tại công ty
- Được làm việc trong môi trường Giáo dục năng động, chuyên nghiệp, cơ sở vật chất hiện đại..
- Thường xuyên tham gia các buổi đào tạo kỹ năng chuyên môn và kiến thức sản phẩm hàng tháng
- Được học hỏi, trau dồi kiến thức về kinh doanh và bán hàng
- Được rèn luyện kỹ năng đánh giá Target và Insight khách hàng.
- Được trang bị công nghệ hiện đại: hệ thống quản trị khách hàng “hỏi là có thông tin”, được huấn luyện kỹ lưỡng, liên tục.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc mới tốt nghiệp các trường Đại học/cao đẳng tất cả các chuyên ngành. Ưu tiên sinh viên khối ngành kinh tế
- Yêu thích và có định hướng về công việc kinh doanh, tư vấn dịch vụ và chăm sóc khách hàng.
- Không nói ngọng, nói lắp, giọng địa phương.
- Có ý thức không ngừng nâng cao trình độ bằng việc tham gia các workshop, seminar, hội thảo,...
- Có laptop cá nhân và không ngại làm cuối tuần.
- Thời gian làm việc: Có thể đăng ký 1 trong 2 ca (Mức lương tương ứng theo từng ca). Từ thứ 3 tới chủ nhật
- Ca 1: Từ 13h00 - 17h00 (Làm việc tối thiểu 22h/tuần
- Ca 2: Từ 13h00 - 21h00 (Làm việc 44h/tuần)', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_80, N'TP. Hồ Chí Minh', 1);
END

-- Job #081: Cộng tác viên Marketing/Event (Học viện Sáng tạo Công nghệ TEKY)
DECLARE @CId_81 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Học viện Sáng tạo Công nghệ TEKY');
IF @CId_81 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Cộng tác viên Marketing/Event' AND CompanyID = @CId_81)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Cộng tác viên Marketing/Event', N'MÔ TẢ CÔNG VIỆC:
- Tổ chức sự kiện, event riêng cho cơ sở học viện phụ trách, bao gồm: phát tờ rơi, đặt booth tại các điểm, school tour, sự kiện tại cơ sở, chung cư, trường học, trung tâm thương mại…nhằm đảm bảo nguồn khách hàng tiềm năng và góp phần thực hiện kế hoạch kinh doanh tại cơ sở.
- Hỗ trợ và liên hệ với các đối tác cũng như nhà phân phối, cung cấp dịch vụ để hỗ trợ sự kiện: in ấn banner, Poster, tờ rơi,…phục vụ sự kiện
- Thực hiện cập nhật hệ thống biển bảng, ấn phẩm truyền thông, bảng tin, tủ trưng bày tại các học viện phụ trách
- Viết content, xây dựng thông điệp truyền thông, sản xuất nội dung truyền thông, idea kịch bản video/ hình ảnh cho các hoạt động tại cơ sở
- Các công việc khác theo yêu cầu của cấp trên

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được làm việc trong môi trường trẻ, năng động và chuyên nghiệp vươn tới toàn cầu.
- Cơ sở vật chất hiện đại, văn phòng rộng rãi thoáng mát đầy đủ tiện nghi.
- Cơ hội làm việc trực tiếp tham gia các dự án giáo dục mang tính quốc tế cao, có sự tham gia của các doanh nghiệp hàng đầu về giáo dục và công nghệ tại Mỹ, Hàn Quốc, Nhật Bản
- Được đào tạo về tư duy quản lý, sáng tạo, phát triển năng lực marketing', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 2,3 các trường Đại học, Cao đẳng
- Khả năng giao tiếp tốt, có kĩ năng quan sát – bao quát công việc, giải quyết nhanh chóng các vấn đề
- Năng nổ, sáng tạo, yêu thích các hoạt động cộng đồng
- Trung thực, nhiệt tình và có trách nhiệm cao với công việc
- Có phương tiện di chuyển và laptop cá nhân
- Có kinh nghiệm tổ chức sự kiện là một lợi thế', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_81, N'TP. Hồ Chí Minh', 1);
END

-- Job #082: .NET Developer (Frontend & Backend) (Công ty TNHH Tư vấn Giải pháp ECOTECH 2A)
DECLARE @CId_82 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Tư vấn Giải pháp ECOTECH 2A');
IF @CId_82 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'.NET Developer (Frontend & Backend)' AND CompanyID = @CId_82)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'.NET Developer (Frontend & Backend)', N'MÔ TẢ CÔNG VIỆC:
- Phát triển Frontend:
- Thực hiện triển khai UI logic, validation và các tương tác người dùng bằng .NET Core (Razor Pages / MVC).
- Sử dụng HTML5/CSS3, JavaScript/jQuery để phát triển giao diện từ template có sẵn.
- Đảm bảo responsive layout và tối ưu hóa hiệu suất phía client-side.
- Kết nối và hiển thị dữ liệu thông qua RESTful API và AJAX.
- Phát triển Backend:
- Xây dựng hệ thống RESTful API, Microservices và thực hiện bảo mật bằng JWT authentication.
- Phân tích hệ thống và tối ưu hóa các câu lệnh truy vấn dữ liệu với Entity Framework và SQL Server.
- Thiết kế cấu trúc dữ liệu SQL Server và đóng gói các dịch vụ bằng Docker/Kubernetes.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thu nhập cạnh tranh từ 10.000.000 VNĐ trở lên.
- Hưởng đầy đủ các chế độ: Lương tháng 13, KPI, thưởng lễ và hoa hồng theo dự án.
- Chế độ BHXH, BHYT và nghỉ phép năm theo quy định của Nhà nước.
- Được tham gia phân tích và triển khai dự án thực tế ngay khi bắt đầu công việc.', N'YÊU CẦU ỨNG VIÊN:
- Có tối thiểu 1 năm kinh nghiệm làm việc với .NET Core.
- Kỹ năng Frontend: Thành thạo .NET Core xử lý UI logic, HTML/CSS, JavaScript, jQuery, Bootstrap và hiểu về mockup UI.
- Kỹ năng Backend: Khả năng phát triển API tốt với .NET Core, nắm vững Entity Framework, SQL Server và Microservices.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_82, N'TP. Hồ Chí Minh', 1);
END

-- Job #083: Nhân viên Kinh doanh (Sales) (Công ty TNHH Tư vấn Giải pháp ECOTECH 2A)
DECLARE @CId_83 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Tư vấn Giải pháp ECOTECH 2A');
IF @CId_83 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên Kinh doanh (Sales)' AND CompanyID = @CId_83)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên Kinh doanh (Sales)', N'MÔ TẢ CÔNG VIỆC:
- Tìm kiếm, tiếp cận và tư vấn các giải pháp phần mềm, website cho khách hàng tiềm năng.
- Duy trì mối quan hệ và chăm sóc khách hàng cũ, đồng thời mở rộng tệp khách hàng mới.
- Phối hợp cùng đội ngũ kỹ thuật để đạt được các mục tiêu về doanh số.
- Thực hiện các chương trình khuyến mãi, trưng bày và báo cáo kết quả công việc hàng ngày/tháng.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được đào tạo bài bản về kỹ năng giao tiếp và kiến thức nền tảng công nghệ.
- Thưởng lễ, Tết, lương tháng 13 và tham gia các hoạt động team building, du lịch hàng năm.', N'YÊU CẦU ỨNG VIÊN:
- Có ít nhất 1 năm kinh nghiệm trong lĩnh vực kinh doanh hoặc các vị trí tương đương.
- Ưu tiên sinh viên năm cuối hoặc người tốt nghiệp các ngành Quản trị, Marketing, Thương mại điện tử hoặc IT.
- Có lợi thế nếu từng làm việc với các phần mềm quản lý, ERP, CRM, Website hoặc SaaS.
- Kỹ năng giao tiếp, đàm phán và giải quyết vấn đề tốt.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_83, N'TP. Hồ Chí Minh', 1);
END

-- Job #084: Graphic Designer (Công ty TNHH Tư vấn Giải pháp ECOTECH 2A)
DECLARE @CId_84 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Tư vấn Giải pháp ECOTECH 2A');
IF @CId_84 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Graphic Designer' AND CompanyID = @CId_84)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Graphic Designer', N'MÔ TẢ CÔNG VIỆC:
- Thiết kế các ấn phẩm truyền thông như banner, hình ảnh sản phẩm cho website và mạng xã hội.
- Phối hợp cùng team Marketing để lên ý tưởng nội dung hình ảnh và video ngắn truyền thông.
- Thiết kế các tài liệu hướng dẫn, video giới thiệu sản phẩm cho hệ thống Web-app và YouTube.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mức lương thỏa thuận lên đến 10.000.000 VNĐ tùy theo năng lực.
- Hưởng KPI dự án, các khoản thưởng và tham gia các kỳ nghỉ của công ty.
- Cơ hội làm việc trong môi trường GenZ năng động, sáng tạo.', N'YÊU CẦU ỨNG VIÊN:
- Thành thạo các công cụ thiết kế chuyên nghiệp: Photoshop, Illustrator, Figma.
- Có tư duy thẩm mỹ tốt, bố cục rõ ràng và am hiểu về thương hiệu.
- Ưu tiên ứng viên có kinh nghiệm thiết kế trong lĩnh vực IT hoặc Digital Marketing.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_84, N'TP. Hồ Chí Minh', 1);
END

-- Job #085: IT Help Desk / Tester (Công ty TNHH Tư vấn Giải pháp ECOTECH 2A)
DECLARE @CId_85 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Tư vấn Giải pháp ECOTECH 2A');
IF @CId_85 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'IT Help Desk / Tester' AND CompanyID = @CId_85)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'IT Help Desk / Tester', N'MÔ TẢ CÔNG VIỆC:
- Thực hiện hỗ trợ kỹ thuật và chăm sóc khách hàng trong quá trình sử dụng sản phẩm.
- Tham gia vào quy trình kiểm thử phần mềm (Tester) để đảm bảo chất lượng trước khi bàn giao.
- Sẵn sàng đi công tác để hỗ trợ dự án khi có yêu cầu từ cấp trên.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Hưởng lương tháng 13 và hoa hồng theo từng dự án tham gia hỗ trợ.
- Được đào tạo chuyên môn và có lộ trình phát triển nghề nghiệp rõ ràng.', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức cơ bản về CNTT và quy trình kiểm thử phần mềm.
- Có thái độ làm việc nhiệt tình, chủ động và chịu khó học hỏi.
- Điểm cộng: Có bằng lái xe ô tô là một lợi thế lớn cho công việc.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_85, N'TP. Hồ Chí Minh', 1);
END

-- Job #086: Thực tập sinh Java Backend Developer (Công ty Phần mềm Odyssey)
DECLARE @CId_86 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Phần mềm Odyssey');
IF @CId_86 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Java Backend Developer' AND CompanyID = @CId_86)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Java Backend Developer', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ phát triển và duy trì các dịch vụ backend bằng ngôn ngữ Java.
- Tham gia thiết kế và phát triển các API RESTful.
- Viết mã nguồn sạch, dễ bảo trì và hiệu quả.
- Tham gia kiểm thử, lập tài liệu và các nhiệm vụ triển khai hệ thống.', N'YÊU CẦU ỨNG VIÊN:
- Đang theo học hoặc vừa tốt nghiệp chuyên ngành CNTT, Khoa học máy tính hoặc các ngành liên quan.
- Có kiến thức cơ bản về lập trình Java và lập trình hướng đối tượng (OOP).
- Hiểu biết cơ bản về REST API và cơ sở dữ liệu SQL (MySQL, PostgreSQL).
- Ưu tiên nếu biết về Spring Boot, Hibernate/JPA hoặc Docker.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_86, N'TP. Hồ Chí Minh', 1);
END

-- Job #087: Thực tập sinh React Frontend Developer (Công ty Phần mềm Odyssey)
DECLARE @CId_87 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Phần mềm Odyssey');
IF @CId_87 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh React Frontend Developer' AND CompanyID = @CId_87)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh React Frontend Developer', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ phát triển giao diện người dùng bằng React.js.
- Xây dựng các thành phần (components) và thư viện frontend có khả năng tái sử dụng.
- Triển khai thiết kế giao diện tương thích (Responsive) và thân thiện với thiết bị di động.
- Phối hợp với backend để tích hợp API.', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức cơ bản về JavaScript, HTML và CSS.
- Làm quen với React.js và kiến trúc dựa trên thành phần.
- Sử dụng thành thạo công cụ quản lý phiên bản Git.
- Ưu tiên ứng viên có kinh nghiệm với TypeScript hoặc các CSS Framework (Tailwind, Bootstrap).', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_87, N'TP. Hồ Chí Minh', 1);
END

-- Job #088: Thực tập sinh Manual Tester (Công ty Phần mềm Odyssey)
DECLARE @CId_88 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Phần mềm Odyssey');
IF @CId_88 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Manual Tester' AND CompanyID = @CId_88)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Manual Tester', N'MÔ TẢ CÔNG VIỆC:
- Thực hiện các kịch bản kiểm thử thủ công cho ứng dụng web và di động.
- Phát hiện, báo cáo và theo dõi quá trình sửa lỗi (bugs).
- Tham gia kiểm thử chức năng, kiểm thử hồi quy và kiểm thử tính khả dụng.
- Đánh giá yêu cầu phần mềm và tạo các kịch bản kiểm thử.', N'YÊU CẦU ỨNG VIÊN:
- Hiểu biết về các khái niệm kiểm thử phần mềm, kịch bản kiểm thử (test cases) và kế hoạch kiểm thử.
- Có tư duy phân tích tốt và chú trọng đến chi tiết.
- Ưu tiên ứng viên biết sử dụng Jira, Trello và có kiến thức về quy trình Agile/Scrum.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_88, N'TP. Hồ Chí Minh', 1);
END

-- Job #089: Thực tập sinh Automated Tester (Công ty Phần mềm Odyssey)
DECLARE @CId_89 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Phần mềm Odyssey');
IF @CId_89 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Automated Tester' AND CompanyID = @CId_89)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Automated Tester', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ viết và thực hiện các kịch bản kiểm thử tự động cho web và mobile.
- Hỗ trợ xây dựng và bảo trì các khung kiểm thử tự động (Automation frameworks).
- Phối hợp với nhà phát triển để tích hợp kiểm thử tự động vào quy trình CI/CD.
- Xác định các khu vực cần tự động hóa trong quy trình kiểm thử.', N'YÊU CẦU ỨNG VIÊN:
- Kiến thức cơ bản về ngôn ngữ lập trình (Java, Python hoặc JavaScript).
- Làm quen với các công cụ tự động hóa như Selenium, Cypress, TestNG hoặc JUnit.
- Ưu tiên ứng viên có kiến thức về CI/CD (Jenkins, GitLab CI) và kiểm thử API.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_89, N'TP. Hồ Chí Minh', 1);
END

-- Job #090: Fresher .NET Software Engineer (Công ty KMS Technology)
DECLARE @CId_90 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty KMS Technology');
IF @CId_90 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Fresher .NET Software Engineer' AND CompanyID = @CId_90)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Fresher .NET Software Engineer', N'MÔ TẢ CÔNG VIỆC:
- Tham gia trực tiếp vào tất cả các hoạt động phát triển phần mềm theo quy trình Scrum.
- Thiết kế và triển khai các tính năng hoặc hệ thống con bằng công nghệ .NET.
- Viết mã nguồn chất lượng cao, thực hiện unit testing và sửa lỗi (bug).
- Hoàn thiện tài liệu và các tiêu chuẩn trong "Definition of Done" trước khi bàn giao cho đội Testing.
- Báo cáo tiến độ và kết quả công việc nội bộ hoặc trực tiếp với khách hàng.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Lộ trình phát triển sự nghiệp đa dạng (Software Services, Product Development, Consulting).
- Thu nhập cạnh tranh cùng thưởng hiệu suất hàng năm.
- Làm việc trong mô hình Hybrid, thời gian linh hoạt (Flexible working time).
- Được đào tạo chuyên sâu về các công nghệ hot-trend và kỹ năng mềm.
- Văn phòng hiện đại, đầy đủ tiện ích và các hoạt động teambuilding, tiệc cuối năm hoành tráng.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc mới tốt nghiệp chuyên ngành CNTT hoặc liên quan (kinh nghiệm dưới 1 năm).
- GPA từ 7.5 trở lên và có tối thiểu 3 tháng thực tập về kỹ thuật phần mềm.
- Tiếng Anh trình độ Upper-intermediate trở lên.
- Nắm vững OOP, cấu trúc dữ liệu, giải thuật và các công nghệ .NET (ASP.NET Core, C#).
- Quen thuộc với HTML, CSS, JavaScript, RESTful APIs và SQL Server (Biết NoSQL/DevOps là điểm cộng).
- Có kinh nghiệm sử dụng Entity Framework, LINQ và các công cụ quản lý nguồn (Git).', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_90, N'TP. Hồ Chí Minh', 1);
END

-- Job #091: Business Development Intern (Project Support) (Công ty Cổ phần Tmark)
DECLARE @CId_91 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tmark');
IF @CId_91 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Business Development Intern (Project Support)' AND CompanyID = @CId_91)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Business Development Intern (Project Support)', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ phát triển và làm việc trực tiếp với khách hàng, đối tác.
- Theo dõi, cập nhật tiến độ các dự án và phối hợp cùng các bộ phận liên quan.
- Tham gia chuẩn bị hồ sơ chào dịch vụ, proposal, báo giá và các tài liệu phục vụ việc làm việc với khách hàng.
- Nghiên cứu, đề xuất phương án triển khai dự án phù hợp với nhu cầu khách hàng.
- Hỗ trợ sắp xếp nội dung cho các buổi họp, pitching với khách hàng/đối tác.
- Tổng hợp thông tin, báo cáo tiến độ và xử lý các công việc phát sinh trong quá trình triển khai.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Phụ cấp thực tập: 2.000.000 VND/tháng + thưởng.
- Được đào tạo kỹ năng: phân tích thị trường, chào sản phẩm, quản lý data CRM.
- Cơ hội tham gia phát triển sản phẩm thực tế cùng đội ngũ Dev và Business.
- Chứng nhận thực tập và hỗ trợ CV sau kỳ thực tập.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc mới tốt nghiệp ngành Kinh doanh, CNTT, Thương mại điện tử, Marketing….
- Có hiểu biết cơ bản về sản phẩm công nghệ hoặc phần mềm số là một lợi thế.
- Giao tiếp tốt, chủ động, ham học hỏi.
- Tư duy logic, cẩn thận trong nhập liệu và theo dõi quy trình.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_91, N'TP. Hồ Chí Minh', 1);
END

-- Job #092: Thực tập sinh Digital Marketing (Công ty Cổ phần Tmark)
DECLARE @CId_92 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tmark');
IF @CId_92 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Digital Marketing' AND CompanyID = @CId_92)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Digital Marketing', N'MÔ TẢ CÔNG VIỆC:
- Lên ý tưởng và tạo nội dung (bài viết, hình ảnh, video) cho Facebook, Instagram, Website, TikTok....
- Hỗ trợ chạy quảng cáo online (Facebook Ads, Google Ads) và theo dõi kết quả.
- Quản lý, phát triển cộng đồng online và tương tác với người theo dõi.
- Theo dõi, phân tích số liệu để đánh giá hiệu quả nội dung (được hướng dẫn cụ thể).
- Nghiên cứu xu hướng mới, đối thủ và thị trường.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Phụ cấp thực tập: 2.000.000 VND/tháng.
- Môi trường trẻ trung, năng động, được đào tạo bởi đội ngũ có kinh nghiệm.
- Cơ hội trở thành nhân viên chính thức nếu thể hiện tốt.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc mới tốt nghiệp ngành Marketing, Truyền thông, Kinh tế....
- Biết cơ bản về Digital Marketing, mạng xã hội và quảng cáo online.
- Viết tốt, sáng tạo, có tinh thần học hỏi.
- Ưu tiên: Biết sử dụng Canva/Photoshop, quay dựng video hoặc giao tiếp tiếng Anh cơ bản.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_92, N'TP. Hồ Chí Minh', 1);
END

-- Job #093: Thực tập sinh Marketing - Phát triển kinh doanh (Công ty Cổ phần Tmark)
DECLARE @CId_93 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tmark');
IF @CId_93 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Marketing - Phát triển kinh doanh' AND CompanyID = @CId_93)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Marketing - Phát triển kinh doanh', N'MÔ TẢ CÔNG VIỆC:
- Quản trị Fanpage, Group Facebook, đăng bài duy trì để thu hút khách hàng mới.
- Nhắn tin, tư vấn và chăm sóc khách hàng qua Zalo, Facebook.
- Gọi/nghe điện thoại hỗ trợ và giải đáp thắc mắc của khách hàng.
- Cập nhật thông tin sản phẩm mới, các sản phẩm hot trend cho khách hàng.
- Phối hợp xử lý đơn hàng cùng các bộ phận khác.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Hỗ trợ dấu mộc đỏ cho báo cáo thực tập.
- Được đào tạo từ A-Z kỹ năng tư vấn, bán hàng, chốt deal.
- Du lịch 2 lần/năm cùng công ty.', N'YÊU CẦU ỨNG VIÊN:
- Có laptop cá nhân để làm việc.
- Không ngại giao tiếp, yêu thích bán hàng và đam mê kinh doanh.
- Nhanh nhẹn, hòa đồng, sáng tạo.
- Ưu tiên ứng viên có kinh nghiệm bán hàng hoặc CSKH.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_93, N'TP. Hồ Chí Minh', 1);
END

-- Job #094: Thực tập sinh Kinh doanh B2B MiniApp (Công ty Cổ phần Tmark)
DECLARE @CId_94 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tmark');
IF @CId_94 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Kinh doanh B2B MiniApp' AND CompanyID = @CId_94)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Kinh doanh B2B MiniApp', N'MÔ TẢ CÔNG VIỆC:
- Gặp gỡ và tư vấn khách hàng về các thuộc tính của sản phẩm phần mềm.
- Chăm sóc khách hàng trong quá trình trải nghiệm sản phẩm.
- Tìm kiếm khách hàng qua mạng xã hội, sự kiện.
- Triển khai tính năng sản phẩm đến khách hàng.
- Hợp tác với bộ phận marketing để phát triển chiến lược bán hàng.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Lương cơ bản: 1.000.000 VND/tháng + Thưởng hiệu suất + Hoa hồng.
- Hỗ trợ điện thoại, tiền điện thoại và chi phí làm việc.
- Tham gia Teambuilding/Du lịch như nhân viên chính thức.
- Được đào tạo chuyên sâu về kiến thức sản phẩm công nghệ', N'YÊU CẦU ỨNG VIÊN:
- Thích giao tiếp và làm việc với khách hàng.
- Kỹ năng lập kế hoạch, thuyết phục và theo đuổi mục tiêu.
- Năng động, có khả năng giải quyết vấn đề linh hoạt.
- Ưu tiên ứng viên định hướng gắn bó lâu dài.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_94, N'TP. Hồ Chí Minh', 1);
END

-- Job #095: CHUYÊN VIÊN TÍCH HỢP HỆ THỐNG (INTEGRATION SPECIALIST) (TrueCommerce Viet Nam)
DECLARE @CId_95 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'TrueCommerce Viet Nam');
IF @CId_95 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN TÍCH HỢP HỆ THỐNG (INTEGRATION SPECIALIST)' AND CompanyID = @CId_95)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN TÍCH HỢP HỆ THỐNG (INTEGRATION SPECIALIST)', N'MÔ TẢ CÔNG VIỆC:
- Phối hợp triển khai: Làm việc với đội ngũ chuyên gia triển khai nội bộ, khách hàng và các đơn vị tư vấn thứ ba để thiết kế và triển khai các thành phần tích hợp giữa Phần mềm dịch thuật TrueCommerce và hệ thống ERP hiện có của khách hàng.
- Tùy chỉnh hệ thống: Đảm bảo các thành phần tích hợp được tùy chỉnh phù hợp với nhu cầu kinh doanh riêng biệt của từng khách hàng.
- Xây dựng Mapping: Xây dựng và sửa đổi định dạng mapping dữ liệu trao đổi; thực hiện điều chỉnh luồng dữ liệu EDI cho các tích hợp inbound (như Đơn đặt hàng) và outbound.
- Quản trị dự án: Quản lý khối lượng công việc và lịch trình nhiệm vụ; đưa ra các quyết định độc lập để hoàn thành mục tiêu đề ra.
- Hỗ trợ & Báo cáo: Giải quyết các sự cố liên quan đến nền tảng mapping; cung cấp báo cáo tình trạng thường xuyên cho các dự án tích hợp hiện tại.
- Phân tích rào cản: Sử dụng tư duy logic để phân tích và dự đoán các rào cản trong quá trình triển khai sản phẩm để đưa ra phương án xử lý kịp thời.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thu nhập & Phúc lợi: Mức lương cạnh tranh kèm theo gói nghỉ phép có lương hào phóng.
- Môi trường làm việc: Làm việc tại văn phòng (Onsite) trong môi trường toàn cầu chuyên nghiệp, năng động nhưng không kém phần thoải mái (casual work environment).
- Phát triển nghề nghiệp: Được tham gia các chương trình đào tạo, phát triển kỹ năng và các chương trình ghi nhận đóng góp của nhân viên.
- Tác động toàn cầu: Cơ hội làm việc và hỗ trợ các thương hiệu lớn nhất thế giới như Schneider Electric, Siemens, Ocean Spray... trong việc tối ưu hóa chuỗi cung ứng toàn cầu.
- Thông tin bổ sung:
- Ca ngày: 09:00 AM – 06:00 PM
- Ca đêm: 10:00 PM – 07:00 AM (Sáng hôm sau)
- Về TrueCommerce: TrueCommerce là một mạng lưới chuỗi cung ứng toàn cầu có hiệu suất cao, cung cấp khả năng quản lý và theo dõi chuỗi cung ứng tích hợp toàn diện từ đầu đến cuối. Công ty đã hỗ trợ nâng cao hiệu suất chuỗi cung ứng cho nhiều thương hiệu lớn trên thế giới như Schneider Electric, DanoneWave, Siemens, Ocean Spray, v.v..', N'YÊU CẦU ỨNG VIÊN:
- Ngoại ngữ: Tiếng Anh tốt (TOEIC từ 750 trở lên hoặc tương đương).
- Kiến thức chuyên môn: * Hiểu biết về các giải pháp Hoạch định nguồn lực doanh nghiệp (ERP) và chuỗi cung ứng.
- Tư duy & Kỹ năng: * Tư duy logic và giải quyết vấn đề độc lập tốt.
- Khả năng đào tạo khách hàng và các nguồn lực cấp I/II về tính năng sản phẩm.
- Ưu tiên (Big plus): * Có kiến thức về Thương mại điện tử (E-commerce).
- Có nền tảng về EDI hoặc hiểu biết về xử lý lưu trữ dữ liệu tiêu chuẩn.
- Có kinh nghiệm trong quy trình kinh doanh của nhà cung cấp/người bán.
- Kỹ năng phân tích dữ liệu hoặc có nền tảng về IT là một điểm cộng lớn.
- Kỹ năng tổ chức và quản lý thời gian để đáp ứng các cuộc hẹn và nhu cầu của khách hàng.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_95, N'TP. Hồ Chí Minh', 1);
END

-- Job #096: CHUYÊN VIÊN DIGITAL MARKETING (Gateway)
DECLARE @CId_96 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Gateway');
IF @CId_96 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN DIGITAL MARKETING' AND CompanyID = @CId_96)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN DIGITAL MARKETING', N'MÔ TẢ CÔNG VIỆC:
- Quản lý mạng xã hội: Xây dựng chiến lược, lên kế hoạch và quản lý nội dung trên các nền tảng (Facebook, LinkedIn, TikTok, Instagram...). Tương tác và phát triển cộng đồng người theo dõi.
- Sáng tạo nội dung: Lên ý tưởng và sản xuất các định dạng nội dung đa dạng (bài viết, hình ảnh, kịch bản video, blog) để thu hút khách hàng mục tiêu và tăng nhận diện thương hiệu.
- Tối ưu hóa SEO: Nghiên cứu từ khóa, tối ưu hóa nội dung On-page và Off-page cho website để cải thiện thứ hạng trên các công cụ tìm kiếm.
- Quản lý chiến dịch: Lên kế hoạch, thiết lập, theo dõi và tối ưu hóa các chiến dịch quảng cáo (Google Ads, Facebook Ads). Báo cáo hiệu quả định kỳ.', N'YÊU CẦU ỨNG VIÊN:
- Có kinh nghiệm từ 1-2 năm ở vị trí Digital Marketing, Content Marketing hoặc tương đương.
- Nắm vững kiến thức về SEO, thuật toán của các mạng xã hội phổ biến.
- Khả năng viết lách tốt, tư duy sáng tạo và nhạy bén với các xu hướng (trend) mới.
- Biết sử dụng các công cụ phân tích (Google Analytics, Facebook Insights) để đo lường hiệu quả.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_96, N'TP. Hồ Chí Minh', 1);
END

-- Job #097: CHUYÊN VIÊN PHÁT TRIỂN KINH DOANH (BUSINESS DEVELOPMENT) (Gateway)
DECLARE @CId_97 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Gateway');
IF @CId_97 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN PHÁT TRIỂN KINH DOANH (BUSINESS DEVELOPMENT)' AND CompanyID = @CId_97)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN PHÁT TRIỂN KINH DOANH (BUSINESS DEVELOPMENT)', N'MÔ TẢ CÔNG VIỆC:
- Xây dựng quan hệ đối tác: Chủ động tìm kiếm, tiếp cận và thiết lập mối quan hệ hợp tác chiến lược với các đối tác, khách hàng doanh nghiệp (B2B).
- Bán hàng & Đàm phán: Trực tiếp tư vấn, đàm phán các điều khoản hợp đồng và chốt doanh số nhằm đạt mục tiêu kinh doanh.
- Mở rộng thị trường: Nghiên cứu thị trường, phân tích đối thủ cạnh tranh để tìm ra các cơ hội kinh doanh mới và đề xuất chiến lược mở rộng.
- Phân tích hiệu suất: Thu thập dữ liệu bán hàng, phân tích chỉ số kinh doanh (KPIs, tỷ lệ chuyển đổi) và lập báo cáo định kỳ.', N'YÊU CẦU ỨNG VIÊN:
- Kinh nghiệm tối thiểu 1-2 năm trong lĩnh vực Sales B2B, Phát triển kinh doanh hoặc Quan hệ đối tác.
- Tư duy nhạy bén về kinh doanh, hướng tới kết quả và chịu được áp lực doanh số.
- Có khả năng đọc hiểu dữ liệu và sử dụng số liệu để đưa ra các quyết định.
- Kỹ năng giao tiếp, thuyết trình và đàm phán xuất sắc.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_97, N'TP. Hồ Chí Minh', 1);
END

-- Job #098: CHUYÊN VIÊN IT & THIẾT KẾ (IT & PRODUCT DESIGNER) (Gateway)
DECLARE @CId_98 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Gateway');
IF @CId_98 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN IT & THIẾT KẾ (IT & PRODUCT DESIGNER)' AND CompanyID = @CId_98)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN IT & THIẾT KẾ (IT & PRODUCT DESIGNER)', N'MÔ TẢ CÔNG VIỆC:
- Phát triển phần mềm: Tham gia lập trình, xây dựng và bảo trì các sản phẩm công nghệ, hệ thống phần mềm nghiệp vụ hoặc website. Tối ưu hóa hiệu suất và xử lý lỗi (bugs).
- Thiết kế UI/UX & Đồ họa: Thiết kế giao diện (UI) và tối ưu hóa trải nghiệm người dùng (UX) cho nền tảng/ứng dụng. Thiết kế các ấn phẩm đồ họa phục vụ marketing.
- Khoa học dữ liệu: Xây dựng các mô hình phân tích, thu thập và xử lý dữ liệu để cải tiến tính năng sản phẩm và hỗ trợ ra quyết định kinh doanh.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp hoặc đang theo học chuyên ngành CNTT, Khoa học máy tính, Thiết kế hoặc liên quan.
- Về IT/Data: Nắm vững ít nhất một ngôn ngữ lập trình (Python, JavaScript, PHP...), tư duy tốt về cấu trúc dữ liệu và giải thuật. Có khả năng thao tác tốt với cơ sở dữ liệu (như SQL) là một lợi thế lớn.
- Về Thiết kế: Có tư duy thẩm mỹ, hiểu biết về hành trình khách hàng (user journey) và thạo các công cụ thiết kế (Figma, AI, PTS...).
- Kỹ năng giải quyết vấn đề tốt, làm việc độc lập và phối hợp nhóm hiệu quả.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_98, N'TP. Hồ Chí Minh', 1);
END

-- Job #099: CHUYÊN VIÊN VẬN HÀNH (OPERATIONS EXECUTIVE) (Gateway)
DECLARE @CId_99 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Gateway');
IF @CId_99 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN VẬN HÀNH (OPERATIONS EXECUTIVE)' AND CompanyID = @CId_99)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN VẬN HÀNH (OPERATIONS EXECUTIVE)', N'MÔ TẢ CÔNG VIỆC:
- Quản lý chương trình/Dự án: Điều phối các dự án nội bộ, kết nối giữa các phòng ban để đảm bảo quy trình vận hành trơn tru và hoàn thành đúng tiến độ.
- Hỗ trợ Kế toán: Theo dõi thu chi, đối soát công nợ, quản lý hóa đơn chứng từ và hỗ trợ các công việc hành chính văn phòng cơ bản.
- Chăm sóc khách hàng: Tiếp nhận, giải đáp thắc mắc và hỗ trợ khách hàng. Đảm bảo sự hài lòng và tỷ lệ giữ chân khách hàng (retention rate).
- Xây dựng cộng đồng: Lên kế hoạch và triển khai các hoạt động gắn kết cộng đồng người dùng thông qua các nhóm hoặc sự kiện trực tuyến.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Trợ cấp hấp dẫn: Nhận mức trợ cấp S$300/tháng (Đô la Singapore) trong suốt quá trình làm việc, đồng thời có cơ hội xây dựng hồ sơ năng lực (portfolio) thực tế thông qua các dự án.
- Môi trường quốc tế: Cơ hội làm việc toàn cầu mà không phải lo lắng về chi phí xuất ngoại hay các thủ tục visa rườm rà.
- Đào tạo kỹ năng: Được tham gia các buổi đào tạo thực chiến về cách xây dựng thương hiệu cá nhân, kỹ năng viết CV và bí quyết chinh phục các buổi phỏng vấn.
- Hỗ trợ hành chính: Không cần bận tâm về các thủ tục, bạn sẽ được hỗ trợ trọn gói về quy trình quản lý giấy tờ, hồ sơ và chi trả lương chuyên nghiệp.
- Ứng tuyển trực tiếp: Thao tác ứng tuyển dễ dàng, nhanh gọn thông qua cổng thông tin thực tập của chúng tôi.', N'YÊU CẦU ỨNG VIÊN:
- Kinh nghiệm làm việc trong lĩnh vực Hành chính, Vận hành, CSKH hoặc Quản lý dự án.
- Cẩn thận, tỉ mỉ, có kỹ năng sắp xếp và tổ chức công việc khoa học (đặc biệt quan trọng với mảng kế toán và điều phối).
- Sử dụng thành thạo tin học văn phòng (đặc biệt là Excel/Google Sheets) và các công cụ quản lý công việc (Trello, Asana...).
- Kỹ năng giao tiếp khéo léo, khả năng giải quyết xung đột và xử lý tình huống tốt.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_99, N'TP. Hồ Chí Minh', 1);
END

-- Job #100: KỸ SƯ AI (AI Engineer) (CT GROUP)
DECLARE @CId_100 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_100 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'KỸ SƯ AI (AI Engineer)' AND CompanyID = @CId_100)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'KỸ SƯ AI (AI Engineer)', N'MÔ TẢ CÔNG VIỆC:
- Phát triển Mô hình: Thiết kế, huấn luyện, đánh giá và cải tiến các mô hình ML/DL. Tối ưu theo tiêu chí production (độ chính xác, độ trễ, mở rộng, chi phí).
- Triển khai Production: Đưa mô hình AI vào các hệ thống mở rộng (REST/gRPC API, batch processing, realtime/near-realtime pipeline).
- Vận hành MLOps: Xây dựng pipeline MLOps end-to-end: CI/CD, quản lý version (model/data), tự động retraining, giám sát (drift/performance) và A/B testing.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Đại học/Thạc sĩ chuyên ngành KHMT, AI, Machine Learning.
- Tối thiểu 5 năm kinh nghiệm AI/ML, từng triển khai hệ thống trên môi trường production.
- Thành thạo Python và các framework: PyTorch, TensorFlow.
- Nắm vững kiến thức về MLOps, Containerization (Docker, Kubernetes) và Cloud platforms.', N'20 - 35 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_100, N'TP. Hồ Chí Minh', 1);
END

-- Job #101: SENIOR PLATFORM ENGINEER (KỸ SƯ NỀN TẢNG CẤP CAO) (CT GROUP)
DECLARE @CId_101 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_101 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SENIOR PLATFORM ENGINEER (KỸ SƯ NỀN TẢNG CẤP CAO)' AND CompanyID = @CId_101)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SENIOR PLATFORM ENGINEER (KỸ SƯ NỀN TẢNG CẤP CAO)', N'MÔ TẢ CÔNG VIỆC:
- Kiến trúc Nền tảng: Thiết kế kiến trúc và xây dựng Internal Developer Platform (IDP). Định hướng chiến lược hạ tầng Cloud/Hybrid. Thiết kế hệ thống HA, Auto Scaling, DR.
- DevOps & Tự động hóa: Vận hành Kubernetes cluster production quy mô lớn. Chuẩn hóa CI/CD, GitOps. Áp dụng Infrastructure as Code (Terraform/Ansible).
- Observability & Security: Xây dựng hệ thống giám sát (Prometheus, Grafana, ELK, Jaeger) và tiêu chuẩn bảo mật (IAM, RBAC, Container security).
- Leadership: Đóng vai trò Technical Leader, tư vấn kiến trúc trực tiếp cho EM/CTO và mentoring đội ngũ.', N'YÊU CẦU ỨNG VIÊN:
- Tối thiểu 5–8 năm kinh nghiệm DevOps/Cloud/Platform Engineering. Ít nhất 3 năm vận hành hệ thống production quy mô lớn.
- Thành thạo Linux, Kubernetes, IaC (bắt buộc vững Terraform).
- Có kinh nghiệm Cloud (AWS/Azure/GCP). Khả năng scripting tốt (Bash, Python; biết Go là lợi thế).
- Ưu tiên: Chứng chỉ CKA/CKS, AWS/Azure Architect; Từng xây dựng IDP.', N'20 - 35 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_101, N'TP. Hồ Chí Minh', 1);
END

-- Job #102: PLATFORM ENGINEER (CT GROUP)
DECLARE @CId_102 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_102 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'PLATFORM ENGINEER' AND CompanyID = @CId_102)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'PLATFORM ENGINEER', N'MÔ TẢ CÔNG VIỆC:
- Xây dựng Nền tảng: Vận hành Internal Platform phục vụ DevOps. Quản lý hạ tầng Cloud (AWS/Azure/GCP) bằng Terraform/Ansible.
- Container & CI/CD: Vận hành Kubernetes cluster. Triển khai và tối ưu CI/CD pipeline (Jenkins, GitLab CI). Chuẩn hóa quy trình release.
- Giám sát hệ thống: Xây dựng hệ thống Observability (Prometheus, Grafana, ELK).
- Hỗ trợ: Hỗ trợ team Dev cải thiện hiệu năng, bảo mật và chuẩn hóa quy trình DevOps.', N'YÊU CẦU ỨNG VIÊN:
- Tối thiểu 3–5 năm kinh nghiệm DevOps/Cloud/Platform Engineering, từng vận hành hệ thống production.
- Thành thạo Linux, IaC (bắt buộc Terraform).
- Có kinh nghiệm vận hành Kubernetes production, CI/CD, GitOps.
- Hiểu về networking, load balancing, reverse proxy. Biết scripting (Bash, Python).', N'20 - 35 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_102, N'TP. Hồ Chí Minh', 1);
END

-- Job #103: SENIOR KỸ SƯ HỆ THỐNG CNTT (SENIOR IT SYSTEM ENGINEER) (CT GROUP)
DECLARE @CId_103 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_103 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SENIOR KỸ SƯ HỆ THỐNG CNTT (SENIOR IT SYSTEM ENGINEER)' AND CompanyID = @CId_103)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SENIOR KỸ SƯ HỆ THỐNG CNTT (SENIOR IT SYSTEM ENGINEER)', N'MÔ TẢ CÔNG VIỆC:
- Thiết kế & Quản trị: Thiết kế, triển khai hạ tầng On-premise/Hybrid/Cloud. Quản trị Windows/Linux Server, ảo hóa (VMware/Hyper-V) và lưu trữ (SAN/NAS).
- Mạng & Bảo mật: Quản lý hạ tầng mạng (Core/Access), Firewall, VPN. Thiết kế giải pháp Backup/DR, BCP và High Availability (HA).
- Vận hành bậc cao: Tự động hóa hệ thống bằng PowerShell/Bash/Python. Xử lý sự cố nghiêm trọng (L2/L3).
- Đào tạo & Quy trình: Xây dựng SOP, tài liệu kiến trúc và mentoring cho team Junior/Middle.', N'YÊU CẦU ỨNG VIÊN:
- Tối thiểu 5 năm kinh nghiệm quản trị hệ thống (trong đó ≥ 2 năm làm Senior/Leader). Đã triển khai hệ thống ≥ 200 users hoặc multi-site.
- Thành thạo Windows/Linux, ảo hóa. Hiểu sâu Networking (VLAN, Routing, OSPF, Firewall).
- Có kinh nghiệm triển khai Backup (Veeam) và kiểm thử DR Site.', N'20 - 35 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_103, N'TP. Hồ Chí Minh', 1);
END

-- Job #104: SENIOR VẬN HÀNH HỆ THỐNG (SENIOR IT OPERATIONS ENGINEER) (CT GROUP)
DECLARE @CId_104 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_104 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SENIOR VẬN HÀNH HỆ THỐNG (SENIOR IT OPERATIONS ENGINEER)' AND CompanyID = @CId_104)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SENIOR VẬN HÀNH HỆ THỐNG (SENIOR IT OPERATIONS ENGINEER)', N'MÔ TẢ CÔNG VIỆC:
- Đảm bảo SLA: Quản lý vận hành hạ tầng IT (Server, Network, Storage, Cloud) đảm bảo SLA ≥ 99.9%. Giám sát 24/7, xử lý sự cố khẩn cấp (RCA).
- Quản trị hạ tầng: Vận hành ảo hóa (VMware/Hyper-V), Cloud (AWS/Azure/GCP). Quản trị Firewall, VPN, Load Balancer. Thực hiện Backup định kỳ.
- Quy trình chuẩn: Xây dựng SOP, tiêu chuẩn ITIL (Change/Incident/Problem management). Phối hợp team Dev release hệ thống.
- Đào tạo: Mentoring đội ngũ vận hành cấp dưới.', N'YÊU CẦU ỨNG VIÊN:
- Tối thiểu 5 năm kinh nghiệm IT Operations/System Engineer. Từng vận hành hệ thống production ≥ 200 users.
- Thành thạo Windows/Linux Server, ảo hóa, HA, Networking vững (VLAN, Firewall, VPN).
- Có khả năng scripting (PowerShell/Bash) để tự động hóa. Hiểu quy trình ITIL. Chịu được áp lực xử lý sự cố khẩn cấp.', N'20 - 35 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_104, N'TP. Hồ Chí Minh', 1);
END

-- Job #105: CHUYÊN VIÊN VẬN HÀNH HẠ TẦNG (SYSTEM OPERATIONS SPECIALIST) (CT GROUP)
DECLARE @CId_105 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_105 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN VẬN HÀNH HẠ TẦNG (SYSTEM OPERATIONS SPECIALIST)' AND CompanyID = @CId_105)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN VẬN HÀNH HẠ TẦNG (SYSTEM OPERATIONS SPECIALIST)', N'MÔ TẢ CÔNG VIỆC:
- Giám sát và đảm bảo hệ thống Server, Network, Storage hoạt động ổn định.
- Quản trị Windows Server (AD, DNS, DHCP, File Server), Linux Server và môi trường ảo hóa.
- Cấu hình và hỗ trợ vận hành thiết bị mạng (Switch, Router, Firewall). Thực hiện Backup/Restore (Veeam).
- Xử lý sự cố hệ thống mức độ L1/L2. Cập nhật tài liệu kỹ thuật, SOP.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Cao đẳng/Đại học chuyên ngành CNTT, Mạng máy tính.
- 1–3 năm kinh nghiệm vận hành hệ thống (System Admin/IT Support).
- Hiểu biết Windows/Linux cơ bản, mạng TCP/IP, VLAN, Routing. Biết Scripting là một điểm cộng.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_105, N'TP. Hồ Chí Minh', 1);
END

-- Job #106: CHUYÊN VIÊN VẬN HÀNH ỨNG DỤNG (IT OPERATIONS SPECIALIST) (CT GROUP)
DECLARE @CId_106 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_106 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN VẬN HÀNH ỨNG DỤNG (IT OPERATIONS SPECIALIST)' AND CompanyID = @CId_106)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN VẬN HÀNH ỨNG DỤNG (IT OPERATIONS SPECIALIST)', N'MÔ TẢ CÔNG VIỆC:
- Giám sát tình trạng hoạt động hàng ngày của Server, Network, Storage và dịch vụ CNTT.
- Hỗ trợ quản trị môi trường ảo hóa (VMware/Hyper-V) và Windows/Linux Server cơ bản.
- Quản lý cấu hình mạng cơ bản. Theo dõi monitoring (Zabbix, Prometheus).
- Tiếp nhận và xử lý lỗi L1/L2. Thực hiện Backup/Restore dữ liệu.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Cao đẳng/Đại học chuyên ngành CNTT, Mạng máy tính.
- 1–3 năm kinh nghiệm IT Support/System Admin.
- Hiểu cơ bản hệ điều hành máy chủ và mạng lưới. Cẩn thận, trách nhiệm và có khả năng đọc hiểu tài liệu tiếng Anh.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_106, N'TP. Hồ Chí Minh', 1);
END

-- Job #107: CHUYÊN VIÊN HELPDESK (IT HELPDESK SPECIALIST) (CT GROUP)
DECLARE @CId_107 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_107 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN HELPDESK (IT HELPDESK SPECIALIST)' AND CompanyID = @CId_107)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN HELPDESK (IT HELPDESK SPECIALIST)', N'MÔ TẢ CÔNG VIỆC:
- Tiếp nhận và xử lý yêu cầu CNTT (L1) qua hệ thống ticket, điện thoại, trực tiếp.
- Cài đặt phần mềm, cấu hình máy tính (Windows/macOS) và thiết bị văn phòng.
- Quản lý tài khoản AD (tạo/sửa quyền). Hỗ trợ cấu hình Email, kết nối LAN/WiFi, VPN.
- Phối hợp L2/L3 xử lý sự cố phức tạp. Hướng dẫn người dùng tuân thủ bảo mật nội bộ.
- Chiến lược & Tham mưu: Tham mưu cho Giám đốc Ban DAIT/Ban Lãnh đạo về chiến lược phát triển, nâng cấp các ứng dụng số phục vụ vận hành nội bộ và khách hàng.
- Quản trị phát triển: Lập kế hoạch, tổ chức phát triển và định hướng thiết kế, lựa chọn công nghệ cho các ứng dụng (hướng tới tự động hóa quy trình, tối ưu chi phí và nâng cao trải nghiệm).
- Kiểm soát chất lượng: Kiểm soát chất lượng lập trình, chuẩn hóa quy trình phát triển phần mềm và đảm bảo an toàn, tuân thủ bảo mật.
- Hợp tác & Điều phối: Làm việc với các đối tác nội bộ, đối tác nước ngoài và các bộ phận chuyên môn để làm rõ yêu cầu nghiệp vụ, giải pháp kỹ thuật.
- Quản lý hệ thống: Chỉ đạo nghiệp vụ, hướng dẫn chuyên môn cho các đầu mối IT tại các đơn vị thành viên trực thuộc Tập đoàn.
- Phát triển sản phẩm: Phối hợp phân tích yêu cầu kinh doanh, hành vi người dùng. Điều phối phát triển các sản phẩm/ứng dụng hướng khách hàng (App, Web, Portal, hệ thống tích hợp).
- Thiết kế & Trải nghiệm: Tham gia thiết kế trải nghiệm người dùng (UX/UI), xây dựng luồng chức năng và kiến trúc giải pháp.
- Kiểm soát & Tối ưu: Giám sát chất lượng sản phẩm (tính ổn định, hiệu năng, bảo mật). Theo dõi vận hành sau triển khai, thu thập phản hồi và cải tiến.
- Điều phối & Quản lý: Phân công, giám sát đội ngũ. Làm việc chặt chẽ với các đơn vị Kinh doanh, Marketing và đối tác công nghệ.
- Phân tích yêu cầu: Khảo sát nhu cầu nghiệp vụ nội bộ và chuyển hóa thành yêu cầu kỹ thuật.
- Triển khai & Vận hành: Điều phối phát triển, nâng cấp và vận hành các hệ thống ERP, ITSM, HRM, OMS, báo cáo quản trị...
- Kiểm soát chất lượng: Trực tiếp giám sát chất lượng phát triển phần mềm, quy trình kiểm thử và đưa vào triển khai thực tế.
- Hỗ trợ & Đào tạo: Hướng dẫn, hỗ trợ kỹ thuật cho người dùng và đầu mối IT các đơn vị. Chuẩn hóa quy trình, tài liệu kỹ thuật.
- Quản lý đội ngũ: Phân công, theo dõi hiệu suất nhân sự. Đảm bảo tuân thủ chặt chẽ các quy định về an toàn thông tin.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Trung cấp trở lên chuyên ngành CNTT. 0–2 năm kinh nghiệm (Chấp nhận Fresher có đào tạo).
- Nắm vững phần cứng, Windows/macOS và mạng LAN cơ bản.
- PHÒNG PHÁT TRIỂN ỨNG DỤNG
- 1. TRƯỞNG PHÒNG PHÁT TRIỂN ỨNG DỤNG
- Độ tuổi: Từ 30 tuổi trở lên. Tốt nghiệp Đại học trở lên chuyên ngành CNTT, Kỹ thuật phần mềm, AI, Điện tử Viễn thông...
- Kinh nghiệm: Tối thiểu 03 năm kinh nghiệm quản lý phát triển/vận hành ứng dụng (ưu tiên có kinh nghiệm với hệ thống ERP, ITSM, CRM, TMS hoặc EMS).
- Năng lực chuyên môn: Có kinh nghiệm triển khai dự án theo phương pháp Agile/Scrum. Có kinh nghiệm với phát triển ứng dụng nội bộ/SAP. Nắm vững ngôn ngữ C/C++, Python.
- 2. PHÓ PHÒNG ỨNG DỤNG KHÁCH HÀNG
- Độ tuổi: Từ 30 tuổi trở lên. Tốt nghiệp Đại học trở lên chuyên ngành CNTT hoặc liên quan.
- Kinh nghiệm: Tối thiểu 03 năm kinh nghiệm phát triển/triển khai ứng dụng hướng khách hàng và sản phẩm số. Có kinh nghiệm làm việc với App/Web, API, hệ thống tích hợp.
- Năng lực: Tư duy sản phẩm nhạy bén, hiểu sâu về UX/UI và mục tiêu kinh doanh. Nắm vững quy trình Agile/Scrum. Sử dụng thành thạo C/C++, Python...
- 3. PHÓ PHÒNG ỨNG DỤNG NỘI BỘ
- Độ tuổi: Từ 30 tuổi trở lên. Tốt nghiệp Đại học trở lên chuyên ngành CNTT hoặc liên quan.
- Kinh nghiệm: Tối thiểu 03 năm kinh nghiệm phát triển/triển khai ứng dụng nội bộ. Ưu tiên có kinh nghiệm sâu về ERP, ITSM, CRM, HRM.
- Năng lực: Kinh nghiệm thực chiến Agile/Scrum và phát triển ứng dụng nội bộ/SAP. Thành thạo C/C++, Python...
- Kỹ năng giao tiếp tốt, kiên nhẫn, thân thiện và hỗ trợ người dùng nhiệt tình.
- Kỹ năng mềm: Kỹ năng hoạch định, tổ chức, lãnh đạo, đàm phán và thuyết phục xuất sắc. Đọc hiểu tài liệu Tiếng Anh chuyên ngành tốt.
- Kỹ năng mềm: Lãnh đạo, điều hành công việc, giải quyết vấn đề. Tiếng Anh chuyên ngành tốt.
- Kỹ năng mềm: Quản lý dự án, tổ chức công việc và giao tiếp liên phòng ban xuất sắc.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_107, N'TP. Hồ Chí Minh', 1);
END

-- Job #108: FULLSTACK DEVELOPER (CT GROUP)
DECLARE @CId_108 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_108 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'FULLSTACK DEVELOPER' AND CompanyID = @CId_108)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'FULLSTACK DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Phát triển, tùy chỉnh và mở rộng các chức năng (module) cho hệ thống HRM/ERP nội bộ.
- Hiện thực hóa quy trình nghiệp vụ trên hệ thống; tích hợp hệ thống nội bộ với các dịch vụ bên ngoài.
- Tham gia xử lý lỗi, tối ưu hiệu năng backend và hỗ trợ phát triển giao diện (form, dashboard, cấu hình hiển thị).
- Phối hợp cùng BA/HR/PM triển khai và cải tiến các quy trình vận hành.', N'YÊU CẦU ỨNG VIÊN:
- Có 3–5 năm kinh nghiệm phát triển phần mềm (thiên về Backend/ERP).
- Backend: Thành thạo Python (ưu tiên) hoặc ngôn ngữ tương đương. Hiểu và phát triển tốt RESTful API. Kinh nghiệm làm việc với CSDL quan hệ (PostgreSQL/MySQL).
- Hệ thống: Có kinh nghiệm customize framework/nền tảng open-source (Frappe, Odoo). Hiểu kiến trúc ứng dụng doanh nghiệp (multi-module, workflow), caching, background job.
- Frontend: Nắm cơ bản framework Frontend (React/Vue). Thành thạo HTML, CSS, JavaScript; có khả năng chỉnh sửa form, layout và gọi API.', N'20 - 35 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_108, N'TP. Hồ Chí Minh', 1);
END

-- Job #109: TRƯỞNG PHÒNG QUẢN TRỊ DỰ ÁN VÀ TUÂN THỦ (CT GROUP)
DECLARE @CId_109 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_109 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'TRƯỞNG PHÒNG QUẢN TRỊ DỰ ÁN VÀ TUÂN THỦ' AND CompanyID = @CId_109)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'TRƯỞNG PHÒNG QUẢN TRỊ DỰ ÁN VÀ TUÂN THỦ', N'MÔ TẢ CÔNG VIỆC:
- Chiến lược & Tham mưu: Đề xuất và tham mưu cho Giám đốc Ban DAIT/Ban Lãnh đạo các chiến lược, chính sách nhằm đảm bảo tuân thủ quy định và tiêu chuẩn.
- IT Governance: Xây dựng và duy trì mô hình quản trị CNTT, Data & AI cùng các quy trình tiêu chuẩn. Đảm bảo các hoạt động công nghệ phù hợp chiến lược doanh nghiệp, kiểm soát rủi ro tốt.
- Quản trị Dự án (PMO): Quản lý danh mục chương trình, dự án CNTT – Data – AI. Thiết lập và giám sát tiến độ, phạm vi, nguồn lực và rủi ro.
- Phân tích Nghiệp vụ (BA) & Kiểm soát (QA/QC): Thu thập, chuẩn hóa yêu cầu nghiệp vụ. Kiểm soát thay đổi yêu cầu và giám sát tuân thủ chất lượng quy trình (ISO 27001, ITIL, COBIT,...).', N'YÊU CẦU ỨNG VIÊN:
- Có ít nhất 03 năm kinh nghiệm ở vị trí tương đương trong lĩnh vực Tuân thủ CNTT hoặc Kiểm toán CNTT.
- Có kiến thức chuyên sâu về GRC (Quản trị, Rủi ro và Tuân thủ).
- Hiểu biết vững về các tiêu chuẩn quốc tế về CNTT (PCI DSS, ISO 27000, ITIL, NIST...).
- Kỹ năng hoạch định, tổ chức điều hành công việc, thuyết phục và lãnh đạo đội ngũ xuất sắc. Đọc hiểu tài liệu Tiếng Anh chuyên ngành tốt.', N'20 - 35 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_109, N'TP. Hồ Chí Minh', 1);
END

-- Job #110: CHUYÊN VIÊN QUẢN TRỊ DỰ ÁN (PMO) (CT GROUP)
DECLARE @CId_110 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_110 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN QUẢN TRỊ DỰ ÁN (PMO)' AND CompanyID = @CId_110)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN QUẢN TRỊ DỰ ÁN (PMO)', N'MÔ TẢ CÔNG VIỆC:
- Quản trị & Theo dõi Dự án: Theo dõi danh mục các dự án CNTT – Data – AI. Cập nhật, giám sát tiến độ, phạm vi, nguồn lực và rủi ro. Chuẩn hóa tài liệu quản trị (Project Charter, Plan, Report...).
- Phân tích Nghiệp vụ (BA): Phối hợp thu thập, phân tích, làm rõ và chuẩn hóa yêu cầu từ các đơn vị.
- Kiểm soát Chất lượng (QA/QC): Theo dõi việc tuân thủ quy trình quản lý dự án, quy trình phát triển và các chính sách nội bộ. Phát hiện sớm rủi ro về tiến độ và chất lượng.
- Tuân thủ CNTT: Giám sát tuân thủ tiêu chuẩn CNTT. Là đầu mối tổng hợp thông tin phục vụ kiểm toán nội bộ và báo cáo quản trị.', N'YÊU CẦU ỨNG VIÊN:
- Độ tuổi: Từ 30 tuổi trở lên. Tốt nghiệp Đại học trở lên chuyên ngành CNTT, Hệ thống thông tin, Quản trị dự án, Quản trị rủi ro...
- Tối thiểu 02–03 năm kinh nghiệm tham gia quản lý hoặc hỗ trợ quản lý dự án CNTT. (Ưu tiên ứng viên có kinh nghiệm PMO, QA/QC, Tuân thủ CNTT / Kiểm toán CNTT).
- Hiểu biết cơ bản về PMO, GRC. Có kiến thức về các tiêu chuẩn ISO 27001, ITIL, COBIT, NIST CSF là một lợi thế.
- Kỹ năng tổng hợp, phân tích báo cáo và tiếng Anh chuyên ngành tốt.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_110, N'TP. Hồ Chí Minh', 1);
END

-- Job #111: CHUYÊN VIÊN KIỂM SOÁT CHẤT LƯỢNG (QA/QC - TRỌNG TÂM AUTOMATION) (CT GROUP)
DECLARE @CId_111 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_111 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN KIỂM SOÁT CHẤT LƯỢNG (QA/QC - TRỌNG TÂM AUTOMATION)' AND CompanyID = @CId_111)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN KIỂM SOÁT CHẤT LƯỢNG (QA/QC - TRỌNG TÂM AUTOMATION)', N'MÔ TẢ CÔNG VIỆC:
- Chiến lược & Framework: Phân tích yêu cầu, xác định phạm vi và xây dựng Automation Test Strategy. Thiết kế, phát triển Automation Framework cho UI (Selenium/Cypress/Playwright) và API testing (REST Assured/Postman).
- CI/CD: Tích hợp automation test vào CI/CD pipeline. Phối hợp với DevOps để tối ưu thời gian chạy test và tăng độ tin cậy.
- Thực thi & Quản lý lỗi: Thực hiện manual/exploratory testing cho các nghiệp vụ phức tạp. Phát hiện, phân loại, theo dõi lỗi và phối hợp phân tích root cause.
- Cải tiến & Mentoring: Đề xuất cải tiến QA process. Hướng dẫn và mentoring cho Junior/Mid QA về tư duy và kỹ thuật automation.', N'YÊU CẦU ỨNG VIÊN:
- Tối thiểu 5–7 năm kinh nghiệm trong lĩnh vực QC/QA, trong đó có ít nhất 3–4 năm kinh nghiệm chuyên sâu về Automation Testing.
- Có kinh nghiệm xây dựng framework từ đầu hoặc tái cấu trúc. Quen thuộc với môi trường Agile/Scrum, CI/CD & DevOps.
- Thành thạo ít nhất một ngôn ngữ: Java, JavaScript/TypeScript, Python. Hiểu rõ OOP và Clean code.
- Ưu tiên có kinh nghiệm về Performance testing (JMeter, k6) và Security testing.', N'20 - 35 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_111, N'TP. Hồ Chí Minh', 1);
END

-- Job #112: CHUYÊN VIÊN QUẢN TRỊ CNTT (IT GOVERNANCE) (CT GROUP)
DECLARE @CId_112 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CT GROUP');
IF @CId_112 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN QUẢN TRỊ CNTT (IT GOVERNANCE)' AND CompanyID = @CId_112)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN QUẢN TRỊ CNTT (IT GOVERNANCE)', N'MÔ TẢ CÔNG VIỆC:
- Khung Quản trị: Xây dựng, triển khai và vận hành khung IT Governance phù hợp với chiến lược doanh nghiệp. Thiết lập chính sách, tiêu chuẩn.
- Kiểm soát & Tuân thủ: Xây dựng hệ thống kiểm soát nội bộ IT. Theo dõi tuân thủ quy định nội bộ/pháp lý và phối hợp thực hiện kiểm toán định kỳ.
- Quản trị Rủi ro: Đánh giá, nhận diện rủi ro công nghệ. Theo dõi chỉ số rủi ro và đề xuất biện pháp phòng ngừa.
- Đo lường Hiệu quả: Xây dựng KPI, thiết lập dashboard báo cáo quản trị và theo dõi hiệu suất dịch vụ, dự án CNTT.
- Đề xuất và tham mưu cho Giám đốc Ban DAIT/Ban Lãnh đạo Tập đoàn các chiến lược, chính sách về an toàn thông tin.
- Tư vấn, thiết kế, triển khai và duy trì kiến trúc an ninh thông tin tổng thể cho Tập đoàn và các đơn vị thành viên.
- Thiết kế kiến trúc an ninh cho hạ tầng, nền tảng, ứng dụng, dữ liệu và cloud, đảm bảo an ninh được tích hợp ngay từ thiết kế (Security by design).
- Quản trị và Vận hành:
- Xây dựng đội ngũ giám sát an ninh (SOC) tập trung và phản ứng nhanh với sự cố an ninh thông tin.
- Ứng dụng Threat Intelligence và AI để phát hiện sớm các cuộc tấn công.
- Xây dựng đội ngũ kiểm thử an ninh: dò quét, kiểm thử và vá lỗ hổng bảo mật định kỳ.
- Quản trị rủi ro, tuân thủ và chính sách an ninh.
- Nâng cao nhận thức và văn hóa an ninh thông tin cho người dùng.
- Công tác tác nghiệp:
- Nghiên cứu xây dựng cơ chế, chính sách (quy chế, quy định, quy trình) trong hoạt động quản lý an toàn thông tin.
- Thực hiện rà soát hệ thống cơ sở hạ tầng vật lý, CNTT, các hoạt động sản xuất kinh doanh nhằm phân tích rủi ro trên toàn hệ thống.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Đại học chuyên ngành: CNTT, Hệ thống thông tin, Quản trị CNTT hoặc liên quan.
- Tối thiểu 3–5 năm kinh nghiệm trong lĩnh vực CNTT hoặc quản trị CNTT.
- Có kinh nghiệm thực tiễn về IT Governance, IT Compliance, hoặc IT Risk.
- Hiểu biết sâu về IT Governance Framework, Quản trị rủi ro CNTT, Kiểm soát nội bộ IT và có kỹ năng phân tích xuất sắc.
- PHÒNG SECURITY
- 1.TRƯỞNG PHÒNG AN NINH THÔNG TIN
- Có ít nhất 03 năm kinh nghiệm ở vị trí tương đương tại các Công ty, tập đoàn lớn.
- Có kiến thức/kinh nghiệm chuyên sâu trong việc xây dựng, phát triển, vận hành, quản trị hệ thống An ninh thông tin.
- Có các chứng chỉ quốc tế về An ninh thông tin như: CISSP, OSCP, CISA, ISO27001...
- Có kinh nghiệm trực tiếp tham gia xử lý các sự cố về An toàn thông tin.
- Khả năng giao tiếp và đọc hiểu tài liệu tiếng Anh chuyên ngành tốt.
- Kỹ năng hoạch định, tổ chức điều hành công việc, thuyết phục và đào tạo nhân viên.', N'20 - 35 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_112, N'TP. Hồ Chí Minh', 1);
END

-- Job #113: Thực tập sinh Kỹ sư Kiểm thử (Test Engineer Intern) (Công ty XSUNT)
DECLARE @CId_113 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty XSUNT');
IF @CId_113 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Kỹ sư Kiểm thử (Test Engineer Intern)' AND CompanyID = @CId_113)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Kỹ sư Kiểm thử (Test Engineer Intern)', N'MÔ TẢ CÔNG VIỆC:
- Tiến hành kiểm thử chức năng và dữ liệu cho các dự án phát triển và vận hành.
- Tham gia thảo luận và phân tích yêu cầu, biên soạn các kịch bản kiểm thử (test cases) và nộp báo cáo kiểm thử.
- Phân tích, xác định nguyên nhân và báo cáo các lỗi (defects) phát hiện được trong quá trình kiểm thử.', N'YÊU CẦU ỨNG VIÊN:
- Chuyên ngành Khoa học Máy tính hoặc Kỹ thuật, trình độ Cử nhân trở lên.
- Hiểu rõ các phương pháp và quy trình kiểm thử phần mềm.
- Nắm được cú pháp T-SQL cơ bản và sử dụng thành thạo các công cụ MS Office', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_113, N'TP. Hồ Chí Minh', 1);
END

-- Job #114: Thực tập sinh Phân tích nghiệp vụ (BA) (Công ty TNHH Hệ thống Thông tin FPT (FPT IS))
DECLARE @CId_114 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Hệ thống Thông tin FPT (FPT IS)');
IF @CId_114 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Phân tích nghiệp vụ (BA)' AND CompanyID = @CId_114)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Phân tích nghiệp vụ (BA)', N'MÔ TẢ CÔNG VIỆC:
- Tiếp nhận, phân tích và chủ động tư vấn các yêu cầu tính năng sản phẩm.
- Lập và chuẩn bị các tài liệu, hồ sơ cho yêu cầu phát triển và chuyển cho bộ phận lập trình thực hiện.
- Tham gia phối hợp với tester kiểm tra kết quả phát triển, đảm bảo phù hợp với nội dung yêu cầu đã thống nhất.
- Soạn thảo và ban hành tài liệu hướng dẫn sử dụng sản phẩm công nghệ cho người dùng cuối.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3, 4 hoặc mới tốt nghiệp CĐ/ĐH chuyên ngành CNTT/ Hệ thống thông tin.
- Có thể thực tập fulltime từ 3 tháng trở lên.
- Có kiến thức về phân tích thiết kế hệ thống hoặc công nghệ phần mềm là một lợi thế.
- Tư duy phân tích, tổng hợp yêu cầu.
- Nhiệt tình, trách nhiệm, có thể làm việc độc lập hoặc theo nhóm.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_114, N'TP. Hồ Chí Minh', 1);
END

-- Job #115: Thực tập sinh Kiểm thử phần mềm (Công ty TNHH Hệ thống Thông tin FPT (FPT IS))
DECLARE @CId_115 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Hệ thống Thông tin FPT (FPT IS)');
IF @CId_115 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Kiểm thử phần mềm' AND CompanyID = @CId_115)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Kiểm thử phần mềm', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ kiểm thử phần mềm cho các dự án.
- Hỗ trợ lập chiến lược test, kế hoạch thực hiện test.
- Được đào tạo test plan, test design, test case.
- Lập báo cáo về tình trạng test.
- Phối hợp với các nhóm khác để hoàn thành tốt công việc.', N'YÊU CẦU ỨNG VIÊN:
- Đang là sinh viên năm 4 hoặc đã tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc tương đương.
- Yêu thích và có định hướng theo tester.
- Có tính cẩn thận, tỉ mỉ, kiên nhẫn, có trách nhiệm trong công việc.
- Ưu tiên thực tập fulltime ít nhất 3 tháng.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_115, N'TP. Hồ Chí Minh', 1);
END

-- Job #116: Thực tập sinh Tư vấn triển khai ERP (Công ty TNHH Hệ thống Thông tin FPT (FPT IS))
DECLARE @CId_116 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Hệ thống Thông tin FPT (FPT IS)');
IF @CId_116 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Tư vấn triển khai ERP' AND CompanyID = @CId_116)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Tư vấn triển khai ERP', N'MÔ TẢ CÔNG VIỆC:
- Khảo sát và thu thập yêu cầu từ khách hàng.
- Phân tích yêu cầu, phân tích và giải quyết GAP, đề xuất giải pháp nhằm đáp ứng tốt nhất yêu cầu của khách hàng.
- Xây dựng giải pháp, thực hiện và kiểm tra giải pháp trên hệ thống.
- Kiểm thử hệ thống và đào tạo người dùng kiểm thử, sử dụng hệ thống.
- Hướng dẫn, hỗ trợ khách hàng vận hành hệ thống.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên sắp tốt nghiệp hoặc đã tốt nghiệp Đại học/Cao đẳng chuyên ngành: Hệ Thống Thông Tin Quản Lý, Quản lý Công Nghiệp, Nhân sự tiền lương, Kế toán – Tài chính, CNTT….
- Yêu thích và định hướng trở thành chuyên gia trong lĩnh vực ERP.
- Có khả năng trình bày, thuyết trình để hướng dẫn đào tạo khách hàng, làm việc độc lập, nhóm.
- Có khả năng nghiên cứu cao.
- Tiếng Anh: đọc hiểu tài liệu chuyên ngành, giao tiếp tốt.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_116, N'TP. Hồ Chí Minh', 1);
END

-- Job #117: Thực tập sinh Kinh doanh (Công ty TNHH Hệ thống Thông tin FPT (FPT IS))
DECLARE @CId_117 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Hệ thống Thông tin FPT (FPT IS)');
IF @CId_117 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Kinh doanh' AND CompanyID = @CId_117)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Kinh doanh', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ, tìm kiếm giới thiệu tới khách hàng các giải pháp và dịch vụ của Công ty.
- Hỗ trợ các hồ sơ thủ tục cho các hoạt động đấu thầu, quản trị dự án.
- Hỗ trợ theo dõi các thủ tục ký kết hợp đồng dịch vụ.
- Thực hiện các công việc khác theo sự phân công của Cán bộ quản lý trực tiếp.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3, 4 hoặc đã tốt nghiệp chuyên ngành: Quản Trị Kinh Doanh, Thương Mại, Xuất Nhập Khẩu, Ngoại ngữ,….
- Ưu tiên sử dụng được tiếng Anh.
- Yêu thích và có định hướng phát triển trong lĩnh vực Kinh doanh B2B.
- Có thể thực tập được fulltime ít nhất 3 tháng.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_117, N'TP. Hồ Chí Minh', 1);
END

-- Job #118: Thực tập sinh Hỗ trợ kinh doanh (Công ty TNHH Hệ thống Thông tin FPT (FPT IS))
DECLARE @CId_118 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Hệ thống Thông tin FPT (FPT IS)');
IF @CId_118 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Hỗ trợ kinh doanh' AND CompanyID = @CId_118)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Hỗ trợ kinh doanh', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ thực hiện các công việc được giao từ Phòng Kinh doanh: hỗ trợ soạn thảo hợp đồng, báo giá, proposal, hồ sơ thầu,...
- Hỗ trợ telesales và hỗ trợ tổ chức event tại Phòng Kinh doanh.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc sắp tốt nghiệp các chuyên ngành: Hành chính, QTKD, Tiếng Anh, ….
- Có thể làm việc fulltime, không còn vướng bận việc học.
- Trung thực, nhanh nhẹn và nhiệt tình với công việc.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_118, N'TP. Hồ Chí Minh', 1);
END

-- Job #119: Thực tập sinh Lập trình (Công ty TNHH Hệ thống Thông tin FPT (FPT IS))
DECLARE @CId_119 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Hệ thống Thông tin FPT (FPT IS)');
IF @CId_119 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Lập trình' AND CompanyID = @CId_119)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Lập trình', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phát triển các ứng dụng trên các nền tảng.
- Tham gia phân tích nghiệp vụ, yêu cầu từ khách hàng.
- Kiểm tra, fix bug sản phẩm.
- Nghiên cứu các công nghệ, giải pháp mới.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc sắp tốt nghiệp chuyên ngành Công nghệ Thông tin hoặc có liên quan.
- Có kiến thức lập trình một trong các ngôn ngữ lập trình như: Java, .NET, C#, ASP.NET, React Native, Python….
- Sẵn sàng học hỏi và có khả năng học hỏi nhanh các công nghệ, ngôn ngữ lập trình mới.
- Ưu tiên có thể thực tập fulltime.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_119, N'TP. Hồ Chí Minh', 1);
END

-- Job #120: Thực tập sinh Nhân sự (Tuyển dụng) (Công ty TNHH Hệ thống Thông tin FPT (FPT IS))
DECLARE @CId_120 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Hệ thống Thông tin FPT (FPT IS)');
IF @CId_120 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Nhân sự (Tuyển dụng)' AND CompanyID = @CId_120)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Nhân sự (Tuyển dụng)', N'MÔ TẢ CÔNG VIỆC:
- Thực tập sinh Nhân sự (Tuyển dụng)
- Tiếp nhận nhu cầu tuyển dụng của các phòng ban.
- Đăng tuyển và tìm kiếm ứng viên thông qua mạng xã hội và các trang thông tin việc làm.
- Chọn lọc hồ sơ và liên hệ đánh giá ứng viên.
- Cập nhật hồ sơ ứng viên.
- Các công việc liên quan khác theo sự phân công của quản lý.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên có định hướng hoặc yêu thích công việc Tuyển dụng và Nhân sự nói chung.
- Có hiểu biết về quy trình tuyển dụng và một số kênh tuyển dụng phổ biến.
- Nhanh nhẹn, ham học hỏi.
- Có thể đi làm full-time.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_120, N'TP. Hồ Chí Minh', 1);
END

-- Job #121: Thực tập sinh Truyền thông (Công ty TNHH Hệ thống Thông tin FPT (FPT IS))
DECLARE @CId_121 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Hệ thống Thông tin FPT (FPT IS)');
IF @CId_121 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Truyền thông' AND CompanyID = @CId_121)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Truyền thông', N'MÔ TẢ CÔNG VIỆC:
- Thực tập sinh Truyền thông
- Tổng hợp tin tức từ các sự kiện nội bộ.
- Viết bài, đăng tin, truyền thông đến nội bộ công ty qua các phương tiện như email, workplace, ….
- Thực hiện các công việc khác theo yêu cầu của trưởng bộ phận.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên đang theo học hoặc sắp tốt nghiệp chuyên ngành: Marketing, Truyền thông, QTKD hoặc các ngành tương đương.
- Nhanh nhẹn, năng động, học hỏi nhanh.
- Có khả năng viết content tốt.
- Có khả năng chụp ảnh, có mắt thẩm mỹ về các ấn phẩm thiết kế.
- Biết thiết kế Canva, dựng clip cơ bản (được đào tạo).
- Yêu thích và có định hướng phát triển lâu dài trong lĩnh vực Marketing.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_121, N'TP. Hồ Chí Minh', 1);
END

-- Job #122: Thực tập sinh Kế toán (Công ty TNHH Hệ thống Thông tin FPT (FPT IS))
DECLARE @CId_122 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Hệ thống Thông tin FPT (FPT IS)');
IF @CId_122 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Kế toán' AND CompanyID = @CId_122)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Kế toán', N'MÔ TẢ CÔNG VIỆC:
- Thực tập sinh Kế toán
- Thực tập kế toán phải thu.
- Thực tập kế toán chi phí, công nợ phải trả.
- Hạch toán chứng từ phát sinh vào phần mềm kế toán Oracle.
- Thao tác các phần mềm chuyên môn liên quan.
- Được đào tạo quy định nội bộ, quy định thuế về hồ sơ chứng từ kế toán.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3, 4 hoặc sắp tốt nghiệp chuyên ngành Tài chính – Kế toán hoặc có liên quan.
- Ưu tiên có kiến thức nghiệp vụ về kế toán.
- Cẩn thận tỉ mỉ trong công việc.
- Yêu thích và định hướng theo nghề kế toán.
- Có thể làm việc fulltime.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_122, N'TP. Hồ Chí Minh', 1);
END

-- Job #123: Thực tập sinh Hành chính (Công ty TNHH Hệ thống Thông tin FPT (FPT IS))
DECLARE @CId_123 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Hệ thống Thông tin FPT (FPT IS)');
IF @CId_123 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Hành chính' AND CompanyID = @CId_123)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Hành chính', N'MÔ TẢ CÔNG VIỆC:
- Thực tập sinh Hành chính
- Quản lý các hồ sơ, giấy tờ, công văn đến, công văn đi.
- Hỗ trợ quản lý phòng họp, đội tạp vụ, thẻ xe đăng ký với tòa nhà.
- Hỗ trợ công tác mua sắm văn phòng.
- Hỗ trợ thanh toán, tổng hợp các chi phí hành chính.
- Thực hiện các công việc khác theo phân công của Chánh văn phòng.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên có định hướng hoặc yêu thích công việc hành chính.
- Nhanh nhẹn, ham học hỏi.
- Có thể đi làm full-time.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_123, N'TP. Hồ Chí Minh', 1);
END

-- Job #124: Lập trình Back-end (Alta Group)
DECLARE @CId_124 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Alta Group');
IF @CId_124 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Lập trình Back-end' AND CompanyID = @CId_124)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Lập trình Back-end', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phát triển các dự án website và hệ thống.
- Viết API kết nối giữa các hệ thống, phục vụ trao đổi dữ liệu với Mobile và Front-end.
- Nghiên cứu các giải pháp mới để tối ưu hóa quá trình làm việc.
- Cắt layout website từ file thiết kế sang dạng HTML.
- Tương tác API với hệ thống back-end được cung cấp.
- Xây dựng mobile app cross-platform trên React Native framework.
- Tương tác với các team Design, Backend API để phát triển tính năng.
- Tìm hiểu công nghệ mới nâng cao hiệu suất và khả năng mở rộng ứng dụng.
- Phân tích và khai thác dữ liệu từ các dataset.
- Xây dựng thuật toán triển khai các hệ thống AI.', N'YÊU CẦU ỨNG VIÊN:
- Thông thạo C#, .NET và SQL.
- Có kiến thức tốt về tư duy lập trình OOP.
- Am hiểu về noSQL và bảo mật cơ bản là một lợi thế.
- Nắm rõ toàn bộ quá trình phát triển web.
- 2. Lập trình Front-end
- Thành thạo ReactJS, Bootstrap, HTML5, CSS, JS.
- Sử dụng được Photoshop để cắt layout.
- Có kiến thức về responsive và debugging trình duyệt.
- 3. Lập trình Mobile (React Native)
- Nắm vững kiến thức phát triển mobile bằng React Native.
- Thành thạo HTML5, CSS3, Javascript và RESTful APIs.
- Có kinh nghiệm sử dụng Git (GitHub/GitLab).
- 4. Lập trình AI
- Thành thạo ngôn ngữ lập trình Python và hệ quản trị SQL (MySQL, MariaDB...).
- Hiểu về Restful và các framework (Tensorflow, Pytorch, Mxnet…) là lợi thế.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_124, N'TP. Hồ Chí Minh', 1);
END

-- Job #125: Business Analyst (BA) (Alta Group)
DECLARE @CId_125 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Alta Group');
IF @CId_125 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Business Analyst (BA)' AND CompanyID = @CId_125)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Business Analyst (BA)', N'MÔ TẢ CÔNG VIỆC:
- Thu thập, phân tích và đặc tả yêu cầu (Layout, BRD, SRS...).
- Phối hợp với đội developer và viết tài liệu hướng dẫn sử dụng.
- Kiểm tra chức năng trước khi release và bàn giao cho khách hàng.', N'YÊU CẦU ỨNG VIÊN:
- Tư duy logic tốt, kỹ năng giải quyết vấn đề và mô hình hóa thông tin.
- Sử dụng thành thạo Draw.io, Visio và Microsoft Office.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_125, N'TP. Hồ Chí Minh', 1);
END

-- Job #126: QC (Tester) (Alta Group)
DECLARE @CId_126 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Alta Group');
IF @CId_126 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'QC (Tester)' AND CompanyID = @CId_126)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'QC (Tester)', N'MÔ TẢ CÔNG VIỆC:
- Thiết kế test case chi tiết và thực hiện kiểm thử (Unit test, API test, Functional test).
- Thiết kế và áp dụng automation test (Selenium) cho sản phẩm.
- Báo cáo lỗi, quản lý lỗi và viết tài liệu HDSD.', N'YÊU CẦU ỨNG VIÊN:
- Dưới 2 năm kinh nghiệm; am hiểu vòng đời phát triển phần mềm.
- Có khả năng lập trình cơ bản và tư duy phân tích tốt.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_126, N'TP. Hồ Chí Minh', 1);
END

-- Job #127: Nhân viên Operation (Alta Group)
DECLARE @CId_127 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Alta Group');
IF @CId_127 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên Operation' AND CompanyID = @CId_127)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên Operation', N'MÔ TẢ CÔNG VIỆC:
- Phối hợp với bộ phận kinh doanh và các phòng ban liên quan trong quá trình tiếp nhận yêu cầu từ khách hàng, hỗ trợ triển khai kế hoạch cung cấp dịch vụ, bán hàng hoặc cho thuê thiết bị theo đúng quy trình của công ty.
- Tham gia công tác chuẩn bị và vận hành tại các sự kiện, bao gồm quản lý thiết bị, sắp xếp và phân bổ nhân sự, đảm bảo các yêu cầu hậu cần được thực hiện đầy đủ và đúng tiến độ.
- Thực hiện việc theo dõi, tổng hợp số liệu, lập báo cáo và hỗ trợ đánh giá kết quả công việc theo yêu cầu của quản lý.
- Phối hợp với các bộ phận liên quan nhằm đảm bảo quá trình triển khai công việc được thực hiện hiệu quả và đáp ứng yêu cầu của khách hàng.
- Thực hiện các công việc khác theo sự phân công của quản lý trực tiếp.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Lương thỏa thuận theo năng lực, review lương 2 lần/năm.
- Được làm việc trong môi trường vui vẻ, năng động, đầy đủ tiện nghi (phòng ăn, GYM, phòng game giải trí với Play Station, Xbox, v.v…).
- Được du lịch mỗi năm (trong hoặc ngoài nước).
- Được tham gia các hoạt động giải trí: BBQ cả ngày, các cuộc thi đá banh, các cuộc thi “Bánh bèo”, v.v… với nhiều phần thưởng có giá trị hiện kim hấp dẫn.
- Được công ty tổ chức sinh nhật và tặng quà, hoặc được mời ăn sinh nhật 12 lần trong năm.
- Được trang bị máy móc hiện đại trong quá trình làm việc.
- Được hưởng đầy đủ các quyền lợi Bảo hiểm, lương tháng 13 theo pháp luật Việt Nam.
- CHƯƠNG TRÌNH THỰC TẬP
- Các vị trí: Thực tập Lập trình AI | Thực tập Business Analyst | Thực tập QC (Tester)
- Đối tượng thực tập:
- Sinh viên năm cuối hoặc đã tốt nghiệp các ngành CNTT, Hệ thống thông tin, Khoa học máy tính.
- Đối với Thực tập QC: Có kiến thức nền tảng về kiểm thử phần mềm, tư duy phân tích lỗi và lập trình cơ bản.
- Đối với Thực tập AI: Kiến thức căn bản về Python và SQL.
- Đối với Thực tập BA: Thành thạo MS Office, tư duy logic và biết sử dụng công cụ thiết kế layout (Draw.io, Visio).
- Đào tạo kỹ năng chuyên môn, kỹ năng mềm và thái độ làm việc chuyên nghiệp.
- Cơ hội tham gia trực tiếp vào các dự án thực tế.
- Cơ hội phỏng vấn lên Fresher với mức lương từ 7 triệu đồng.
- Thời gian đào tạo: Full-time từ 2.5 đến 3 tháng.
- Thưởng: Lương tháng 13, thưởng KPI, thưởng Lễ/Tết hấp dẫn.
- Nghỉ ngơi: 12 ngày phép năm, khám sức khỏe định kỳ, du lịch hàng năm.
- Môi trường: Trẻ trung, năng động, chuyên nghiệp, cơ hội thăng tiến rõ ràng.', N'YÊU CẦU ỨNG VIÊN:
- Giới tính: Nam.
- Học vấn: Sinh viên đã tốt nghiệp các ngành Business, Logistics, Thương mại điện tử,… hoặc các chuyên ngành có liên quan.
- Thái độ: Nhanh nhẹn, chăm chỉ, cầu tiến trong công việc.
- Kỹ năng: Có kỹ năng giao tiếp, xử lý tình huống. Có kỹ năng lập kế hoạch, quản lý thời gian và làm việc nhóm hiệu quả.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_127, N'TP. Hồ Chí Minh', 1);
END

-- Job #128: VỊ TRÍ: INTERN JAVA (Công ty TNHH VTI Education)
DECLARE @CId_128 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH VTI Education');
IF @CId_128 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'VỊ TRÍ: INTERN JAVA' AND CompanyID = @CId_128)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'VỊ TRÍ: INTERN JAVA', N'MÔ TẢ CÔNG VIỆC:
- Được training on job.
- Tham gia phân tích, thiết kế, và cải tiến chức năng cho các sản phẩm dịch vụ của công ty và khách hàng.
- Phối hợp làm việc với team, đưa ra ý tưởng cải tiến sản phẩm.
- Nghiên cứu, tìm hiểu các công nghệ mới, giúp đỡ các team members.
- Tham gia vào các hoạt động và chương trình training của công ty.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Làm việc trong một môi trường chuyên nghiệp, năng động, thân thiện.
- Cơ hội thăng tiến, nâng cao thu nhập cho người có năng lực, tâm huyết và gắn bó.', N'YÊU CẦU ỨNG VIÊN:
- Là sinh viên năm 3, 4 thuộc chuyên ngành CNTT.
- Nắm vững các kiến thức về cấu trúc dữ liệu và thuật toán.
- Có hiểu biết cơ bản về OOP, POP.
- Có hiểu biết về ngôn ngữ lập trình: Java.
- Ưu tiên những bạn có kiến thức tốt về architect, nắm được các kiến thức cơ bản về clean architect, solid, design pattern,.. , từng tham gia các dự án với vai trò backend developer.
- Ưu tiên các bạn có thể đi làm full-time.
- Ưu tiên các bạn có ngoại ngữ EN, JP.
- Ưu tiên các bạn muốn gắn bó lâu dài với ĐV sau khi kết thúc thực tập.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_128, N'TP. Hồ Chí Minh', 1);
END

-- Job #129: VỊ TRÍ: INTERN TESTER (Công ty TNHH VTI Education)
DECLARE @CId_129 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH VTI Education');
IF @CId_129 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'VỊ TRÍ: INTERN TESTER' AND CompanyID = @CId_129)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'VỊ TRÍ: INTERN TESTER', N'MÔ TẢ CÔNG VIỆC:
- Sẽ được đào tạo trực tiếp vào dự án về các công việc của 1 Tester:
- Tạo testview point.
- Create IT, ST case.
- Execute IT, ST.
- Sau khi đào tạo xong sẽ được tham gia vào các dự án để thực hành.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được hướng dẫn bởi các Mentor giàu kinh nghiệm.
- Cấp giấy chứng nhận thực tập từ Tập đoàn VTI.
- Trải nghiệm môi trường làm việc tại doanh nghiệp.', N'YÊU CẦU ỨNG VIÊN:
- Là sinh viên năm 3, 4 thuộc chuyên ngành CNTT.
- Có nền tảng về IT, đã được học hoặc chủ động tìm hiểu các công việc liên quan đến kiểm thử phần mềm.
- Có kỹ năng viết tài liệu tường minh dễ hiểu.
- Thành thạo kỹ năng tin học văn phòng (Excel).
- Có khả năng giao tiếp tốt, linh hoạt trong công việc, thông minh và nhanh nhẹn.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_129, N'TP. Hồ Chí Minh', 1);
END

-- Job #130: Vị trí: Nhân viên lập trình Back End (Công ty Alta Software)
DECLARE @CId_130 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Alta Software');
IF @CId_130 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Vị trí: Nhân viên lập trình Back End' AND CompanyID = @CId_130)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Vị trí: Nhân viên lập trình Back End', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phát triển các dự án website & hệ thống
- Viết API kết nối giữa các hệ thống, và phục vụ trao đổi dữ liệu với mobile & front-end
- Nghiên cứu các giải pháp mới để tối ưu hóa trong quá trình làm việc

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Lương thỏa thuận theo năng lực, review lương 2 lần / năm
- Được làm việc trong môi trường vui vẻ, năng động, đầy đủ tiện nghi (phòng ăn, GYM, phòng game giải trí với Play Station, Xbox, v.v…)
- Được du lịch mỗi năm (trong hoặc ngoài nước)
- Được tham gia các hoạt động giải trí: BBQ cả ngày, các cuộc thi đá banh, các cuộc thi “Bánh bèo”, v.v… với nhiều phần thưởng có giá trị hiện kim hấp dẫn.
- Được công ty tổ chức sinh nhật và tặng quà, hoặc được mời ăn sinh nhật 12 lần trong năm.
- Được trang bị máy móc hiện đại trong quá trình làm việc.
- Được hưởng đầy đủ các quyền lợi Bảo hiểm, lương tháng 13 theo pháp luật Việt Nam.
- NHÂN VIÊN LẬP TRÌNH BACK END
- Để chuẩn bị tốt nguồn nhân lực cho các mục tiêu và chiến lực phát triển trong thời gian sắp tới, Công ty TNHH MTV Phát triển phần mềm Âu Lạc (Alta Software) trân trọng thông báo về chương trình tuyển dụng nhân viên Lập trình Back End như sau:', N'YÊU CẦU ỨNG VIÊN:
- Thông thạo C#, .NET và SQL
- Có kiến thức tốt về tư duy lập trình OOP
- Am hiểu về noSQL là một lợi thế.
- Có kiến thức về bảo mật cơ bản
- Nắm rõ toàn bộ quá trình phát triển web ( thiết kế, phát triển và thực thi)
- Khả năng tự nghiên cứu tài liệu, công nghệ mới
- Năng động, sáng tạo, nhiệt tình trong công việc.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_130, N'TP. Hồ Chí Minh', 1);
END

-- Job #131: Vị trí: Nhân viên lập trình Back End (Công ty Alta Software)
DECLARE @CId_131 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Alta Software');
IF @CId_131 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Vị trí: Nhân viên lập trình Back End' AND CompanyID = @CId_131)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Vị trí: Nhân viên lập trình Back End', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phát triển các dự án website & hệ thống
- Viết API kết nối giữa các hệ thống, và phục vụ trao đổi dữ liệu với mobile & front-end
- Nghiên cứu các giải pháp mới để tối ưu hóa trong quá trình làm việc
- Thực hiện art visual cho sự kiện (Trailer, TVC, Visual, Interactive dance, 3D mapping)
- Có khả năng thiết kế 2D (lên ý tưởng, vẽ concept,…), biết thiết kế 3D
- Vận hành máy in 3D tạo ra sản phẩm theo mẫu được giao
- Cắt, gọt, mài, sơn,… sản phẩm sau khi in
- Thực hiện các công việc khác theo sự phân công của quản lý trực tiếp

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Lương thỏa thuận theo năng lực, review lương 2 lần / năm
- Được làm việc trong môi trường vui vẻ, năng động, đầy đủ tiện nghi (phòng ăn, GYM, phòng game giải trí với Play Station, Xbox, v.v…)
- Được du lịch mỗi năm (trong hoặc ngoài nước)
- Được tham gia các hoạt động giải trí: BBQ cả ngày, các cuộc thi đá banh, các cuộc thi “Bánh bèo”, v.v… với nhiều phần thưởng có giá trị hiện kim hấp dẫn.
- Được công ty tổ chức sinh nhật và tặng quà, hoặc được mời ăn sinh nhật 12 lần trong năm.
- Được trang bị máy móc hiện đại trong quá trình làm việc.
- Được hưởng đầy đủ các quyền lợi Bảo hiểm, lương tháng 13 theo pháp luật Việt Nam.
- THỰC TẬP LẬP TRÌNH BACK END
- (Hình thức thực tập Online)
- Đối tượng thực tập:
- Sinh viên đang học năm cuối hoặc đã tốt nghiệp các ngành Công nghệ thông tin, Khoa học máy tính hoặc các chuyên ngành có liên quan
- Có kiến thức căn bản về C#, .NET và SQL
- Có tư duy lập trình OOP
- Có khả năng tự nghiên cứu tài liệu
- Năng động, có trách nhiệm
- Được trang bị đầy đủ kiến thức, kinh nghiệm về kỹ năng chuyên môn, Thái độ làm việc chuyên nghiệp cũng như những kỹ năng mềm để làm hành trang khi tốt nghiệp ra trường tìm việc làm
- Được trải nghiệm môi trường học tập, làm việc chuyên nghiệp, thực tế
- Có cơ hội tham gia trực tiếp vào các dự án công ty
- Có cơ hội tham gia phỏng vấn vào vị trí Fresher của công ty với mới lương từ 7 triệu net.
- Thời gian thực tập:
- Fulltime từ 2.5 đến 3 tháng
- Thời gian thực tập: Sáng: 09h00 đến 12h00, Chiều: 13h30 đến 18h00. Từ thứ 2 đến trưa thứ 7.
- THỰC TẬP THIẾT KẾ VFX ARTIST
- Đối tượng thực tập
- Sinh viên năm cuối hoặc đã tốt nghiệp các ngành Thiết kế đồ họa, Mỹ thuât, Mỹ thuật công nghiệp hoặc các ngành khác có liên quan
- Có kỹ năng về After Effect, Premier, Photoshop, IIlustration, biết C4D
- Năng động, có trách nhiệm
- Được trang bị đầy đủ kiến thức, kinh nghiệm về kỹ năng chuyên môn, Thái độ làm việc chuyên nghiệp cũng như những kỹ năng mềm để làm hành trang khi tốt nghiệp ra trường tìm việc làm
- Được trải nghiệm môi trường học tập, làm việc chuyên nghiệp, thực tế
- Có cơ hội tham gia trực tiếp vào các dự án công ty
- Có cơ hội tham gia phỏng vấn vào vị trí Fresher của công ty với mới lương từ 7 triệu Net.
- Thời gian thực tập:
- Fulltime từ 2.5 đến 3 tháng
- NHÂN VIÊN THIẾT KẾ VFX ARTIST
- Công ty TNHH Một Thành Viên Ứng Dụng Công Nghệ và Truyền Thông Âu Lạc (Alta Media) là công ty chuyên cung cấp các giải pháp, sản phẩm và dịch vụ Công nghệ thông tin và Truyền thông, đặc biệt là trong lĩnh vực viễn thông và công nghệ điện tử lập trình. Hiện Alta Media đang tuyển dụng vị trí VFX Artist với thông tin về công việc cụ thể như sau:
- Sẽ được hướng dẫn kiến thức mới trong quá trình làm việc.
- Được traning kỹ năng mềm và kinh nghiệm làm việc.
- Được tiếp xúc với nhiều công nghệ mới nhất.
- Khuyến khích tự học, chứng minh năng lực lên skill-set sẽ được tăng lương.
- Có cơ hội tăng lương tùy vào năng lực phát triển của bạn
- Môi trường làm việc:
- • Vui vẻ, năng động, đầy đủ tiện nghi (phòng ăn, GYM, phòng game giải trí với Play Station, Xbox, v.v…)
- • Được du lịch mỗi năm (trong hoặc ngoài nước)
- • Được tham gia các hoạt động giải trí: BBQ cả ngày, các cuộc thi đá banh, các cuộc thi “Bánh bèo”, v.v… với nhiều phần thưởng có giá trị hiện kim hấp dẫn.
- • Được công ty tổ chức sinh nhật và tặng quà, hoặc được mời ăn sinh nhật 12 lần trong năm.
- • Được trang bị máy móc hiện đại trong quá trình làm việc.
- • Được hưởng đầy đủ các quyền lợi Bảo hiểm, lương tháng 13 theo pháp luật Việt Nam.
- THỰC TẬP GIA CÔNG SẢN PHẨM IN 3D
- (Thiết kế & Gia công)
- Được hỗ trợ chứng nhận thực tập khi hoàn thành
- Được đào tạo chuyên môn, kỹ năng mềm
- Có cơ hội trở thành nhân viên chính thức nếu thực tập tốt
- Được làm việc trong môi trường vui vẻ, năng động, đầy đủ tiện nghi (phòng ăn, GYM, phòng giải trí với Play Station, Xbox,…)
- 14624468', N'YÊU CẦU ỨNG VIÊN:
- Thông thạo C#, .NET và SQL
- Có kiến thức tốt về tư duy lập trình OOP
- Am hiểu về noSQL là một lợi thế.
- Có kiến thức về bảo mật cơ bản
- Nắm rõ toàn bộ quá trình phát triển web ( thiết kế, phát triển và thực thi)
- Khả năng tự nghiên cứu tài liệu, công nghệ mới
- Năng động, sáng tạo, nhiệt tình trong công việc.
- Gu thẩm mỹ tốt
- Thông thạo After Effect, Premier, Photoshop, IIlustration, biết C4D
- Có trách nhiệm trong việc hoàn thành công việc, deadline được giao.
- Yêu thích công việc và có định hướng lâu dài với vị trí đã apply.
- Có khả năng đi công tác trong nước và nước ngoài
- Biết sử dụng các phần mềm thiết kế: Blender, Zbrush, Photoshop, Illustrator,…
- Ưu tiên biết triển khai bản thiết kế kỹ thuật từ concept
- Ưu tiên có kỹ năng tạo file 3D căn bản để phù hợp với in 3D
- Ưu tiên biết sử dụng máy in 3D
- Có tinh thần đam mê tìm hiểu công nghệ in 3D
- Cẩn thận, tỉ mỉ, tinh thần trách nhiệm cao trong công việc.
- Fulltime từ 09h00 đến 18h30 từ thứ 2 đến thứ 6 Hoặc
- Parttime: buổi sáng từ 09h00 đến 12h00, buổi chiều từ 13h30 đến 18h30 (có thể làm ít nhất 6 buổi / tuần)
- Hình thức làm việc: Offline tại công ty
- Yêu cầu kỹ năng:', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_131, N'TP. Hồ Chí Minh', 1);
END

-- Job #132: Chuyên Viên Triển Khai [Delivery Consultant] (Công ty Workit)
DECLARE @CId_132 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Workit');
IF @CId_132 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Chuyên Viên Triển Khai [Delivery Consultant]' AND CompanyID = @CId_132)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Chuyên Viên Triển Khai [Delivery Consultant]', N'MÔ TẢ CÔNG VIỆC:
- Lên kế hoạch triển khai cho từng dự án
- Hướng dẫn khách hàng sử dụng phần mềm của công ty tại văn phòng khách hàng hoặc thông qua các công cụ làm việc từ xa
- Khảo sát, ghi nhận các yêu cầu của khách hàng
- Viết tài liệu hướng dẫn sử dụng phần mềm
- Hỗ trợ khách hàng sử dụng phần mềm sau nghiệm thu
- Đưa ra những góp ý, sáng kiến giúp cải tiến qui trình triển khai phần mềm
- Các công việc khác theo công ty yêu cầu
- THÔNG TIN CHUNG:', N'YÊU CẦU ỨNG VIÊN:
- Sức khỏe
- Sức khỏe tốt
- Trình độ học vấn/ chuyên môn
- Cao đẳng, đại học chuyên ngành công nghệ thông tin hoặc kế toán
- Năng lực, kỹ năng
- Khả năng giao tiếp tốt
- Nắm bắt nhanh
- Tư duy logic, phân tích tốt
- Khả năng truyền đạt thông tin tốt
- Khả năng làm việc nhóm hoặc làm việc độc lập
- Khả năng làm việc áp lực cao
- Ham học hỏi để phát triển bản thân
- Ưu tiên
- Kinh nghiệm triển khai dự án phần mềm
- Biết kế toán
- Anh văn giao tiếp tốt
- Biết lập trình mobile
- Điều kiện làm việc:
- Số ngày làm việc trong tuần: Từ thứ 2 đến thứ 7 (thứ 7 làm buổi sáng)
- Máy móc, thiết bị: được trang bị laptop hoặc desktop làm việc tùy theo tính chất công việc
- Các chế độ hỗ trợ khác theo chính sách chung của công ty', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_132, N'TP. Hồ Chí Minh', 1);
END

-- Job #133: Business Analyst – Chuyên viên phân tích nghiệp vụ (Công ty Workit)
DECLARE @CId_133 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Workit');
IF @CId_133 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Business Analyst – Chuyên viên phân tích nghiệp vụ' AND CompanyID = @CId_133)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Business Analyst – Chuyên viên phân tích nghiệp vụ', N'MÔ TẢ CÔNG VIỆC:
- Khảo sát nhu cầu khách hàng
- Hỗ trợ tư vấn, trình bày giải pháp
- Thực hiện phân tích nhu cầu, từ đó xây dựng bộ giải pháp phù hợp đối với từng dự án
- Phối hợp các phòng ban liên quan xây dựng và quản lý các tài liệu nghiệp vụ
- Tham gia phát triển sản phẩm mới
- Tham gia vào quá trình kiểm thử và cải thiện, tối ưu phần mềm
- Tham gia hỗ trợ khách hàng và hỗ trợ triển khai trong các dự án.
- CÔNG VIỆC CHI TIẾT
- Khảo sát, thu thập, phân tích, thống nhất yêu cầu nghiệp vụ của khách hàng, làm việc với các bên liên quan, đặc biệt là người dùng cuối để tìm hiểu đúng nhu cầu của khách hàng.
- Phân tích và định nghĩa yêu cầu nghiệp vụ chi tiết, yêu cầu người dùng, yêu cầu chức năng của sản phẩm, dịch vụ với khách hàng hoặc đối tác hoặc các bộ phận yêu cầu.
- Phân tích chi tiết, xây dựng mockup và viết các tài liệu URD, SRS, Data dictionary,...
- Nghiên cứu thị trường, Nghiên cứu tìm hiểu các sản phẩm tương tự.
- Tham gia vào quá trình kiểm thử chất lượng phần mềm, nghiệm thu sản phẩm trước khi bàn giao cho đơn vị nghiệp vụ.
- Hướng dẫn, hỗ trợ khách hàng, hỗ trợ triển khai, xây dựng các tài liệu đào tạo dự trên mục đích và nhu cầu đào tạo của khách hàng.
- Phối hợp các bộ phận lên kế hoạch khi được phê duyệt triển khai dự án và là đầu mối trao đổi với nghiệp vụ trong suốt quá trình triển khai.
- Phối hợp với các phòng ban liên quan để xử lý các công việc phát sinh thuộc vai trò trách nhiệm của mình trong suốt vòng đời của dự án.
- Tham gia vào việc phối hợp để tiếp thị, quảng bá và bán sản phẩm.
- Thực hiện các công việc khác theo yêu cầu cấp trên.
- THÔNG TIN CHUNG:

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thu nhập: thỏa thuận tùy năng lực
- Thưởng cuối năm, thưởng Lễ/Tết, thưởng theo các chương trình riêng của Công ty
- Được hưởng đầy đủ các chế độ Bảo hiểm xã hội, Bảo hiểm y tế,... các chế độ khác theo Luật lao động Việt Nam
- Được làm việc trong môi trường chuyên nghiệp và thân thiện, có nhiều cơ hội thăng tiến và phát triển nghề nghiệp
- Các chế độ hỗ trợ, phụ cấp khác theo chính sách chung của công ty.', N'YÊU CẦU ỨNG VIÊN:
- Trình độ học vấn
- Tốt nghiệp Cao Đẳng/ Đại Học chuyên ngành.
- Chuyên môn
- Kinh tế, CNTT, Quản trị kinh doanh, Kế toán…
- Năng lực, kỹ năng
- Có khả năng truyền đạt, đào tạo và xử lý vấn đề tốt;
- Khả năng nắm bắt công việc nhanh, quản lý, sắp xếp, xử lý công việc khoa học
- Có khả năng nghiên cứu tài liệu, tổng hợp, trình bày báo cáo tốt và khả năng phân tích nhu cầu khách hàng
- Khả năng làm việc độc lập, phối hợp làm việc nhóm tốt
- Khả năng giao tiếp tốt
- Có khả năng hoạch định công việc, có tinh thần trách nhiệm cao trong công việc
- Ưu tiên
- Ưu tiên ứng viên BA product & UI/UX designer
- Có kiến thức về các giai đoạn kiểm thử phần mềm (auto/manual test, ưu tiên UV có kinh nghiệm auto test)', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_133, N'TP. Hồ Chí Minh', 1);
END

-- Job #134: Chuyên viên Kinh doanh Phần mềm [Sale Executive] (Công ty Workit)
DECLARE @CId_134 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Workit');
IF @CId_134 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Chuyên viên Kinh doanh Phần mềm [Sale Executive]' AND CompanyID = @CId_134)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Chuyên viên Kinh doanh Phần mềm [Sale Executive]', N'MÔ TẢ CÔNG VIỆC:
- Tìm kiếm và phát triển khách hàng mới:
- Chủ động tìm kiếm, tiếp cận khách hàng tiềm năng qua các kênh khác nhau (telesales, mạng xã hội, sự kiện, hội thảo, quan hệ cá nhân, v.v.).
- Thiết lập cuộc hẹn, giới thiệu sản phẩm và tư vấn giải pháp phần mềm phù hợp với nhu cầu khách hàng.
- Tiếp nhận khách hàng tiềm năng được giao từ BD, Marketing để thực hiện bán hàng
- Tư vấn và đàm phán hợp đồng:
- Nắm bắt yêu cầu đưa ra từ khách hàng để đề xuất các giải pháp phần mềm phù hợp.
- Chuẩn bị báo giá, đề xuất phương án ứng dụng, chương trình chiết khấu phù hợp cho từng đối tượng khách hàng
- Tham gia đàm phán, ký kết hợp đồng với khách hàng.
- Quản lý và chăm sóc khách hàng:
- Theo dõi, hỗ trợ khách hàng trong quá trình triển khai và sử dụng phần mềm.
- Giải đáp thắc mắc, xử lý vấn đề phát sinh và duy trì mối quan hệ lâu dài với khách hàng.
- Đề xuất các giải pháp nâng cấp, mở rộng nhằm tối ưu hiệu quả sử dụng phần mềm cho khách hàng.
- Phối hợp nội bộ và báo cáo:
- Làm việc chặt chẽ với các bộ phận liên quan (triển khai, hỗ trợ kỹ thuật) để đảm bảo dịch vụ cung cấp đúng cam kết.
- Thông tin chung:

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thu nhập: thỏa thuận tùy năng lực
- Thưởng cuối năm, thưởng Lễ/Tết, thưởng theo các chương trình riêng của Công ty
- Được hưởng đầy đủ các chế độ Bảo hiểm xã hội, Bảo hiểm y tế,... các chế độ khác theo Luật lao động Việt Nam
- Được làm việc trong môi trường chuyên nghiệp và thân thiện, có nhiều cơ hội thăng tiến và phát triển nghề nghiệp
- Các chế độ hỗ trợ, phụ cấp khác theo chính sách chung của công ty.', N'YÊU CẦU ỨNG VIÊN:
- Trình độ học vấn/ chuyên môn
- Tốt nghiệp Cao đẳng/Đại học chuyên ngành Quản trị Kinh doanh, CNTT, Kinh tế hoặc các ngành liên quan.
- Năng lực, kỹ năng
- Am hiểu về quy trình kinh doanh phần mềm, các mô hình SaaS, On-Premise.
- Thành thạo Microsoft Office, CRM và các công cụ hỗ trợ bán hàng.
- Chủ động, kiên trì, có trách nhiệm và khả năng làm việc dưới áp lực doanh số.
- Đam mê kinh doanh và công nghệ, sẵn sàng học hỏi, cập nhật xu hướng mới.
- Có khả năng làm việc độc lập và phối hợp nhóm tốt.
- Kỹ năng giao tiếp, thuyết trình và đàm phán tốt.
- Kỹ năng tìm kiếm khách hàng, khai thác nhu cầu và tư vấn giải pháp.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_134, N'TP. Hồ Chí Minh', 1);
END

-- Job #135: Nhân Viên Lập Trình (Công ty Workit)
DECLARE @CId_135 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Workit');
IF @CId_135 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân Viên Lập Trình' AND CompanyID = @CId_135)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân Viên Lập Trình', N'MÔ TẢ CÔNG VIỆC:
- Tham gia dự án phát triển ứng dụng trên nền tảng ASP.NET MVC5/ Net Core, sử dụng ngôn ngữ lập trình C#, SQL Server
- Sử dụng HTML5, CSS3, Javascript, Ajax, framwork js: Jquery, Bootstap
- Tham gia dự án phát triển ứng dụng trên nền tảng Mobile sử dụng Android Studio, Java, Swift
- Tham gia chỉnh sửa phần mềm do công ty phát triển theo yêu cầu của khách hàng
- Nghiên cứu giải pháp lập trình giải quyết các yêu cầu của khách hàng
- Đưa ra những góp ý, sáng kiến giúp cải tiến qui trình, tối ưu hóa các giải thuật,nâng cao hiệu suất của phần mềm
- Các công việc khác theo công ty yêu cầu', N'YÊU CẦU ỨNG VIÊN:
- Sức khỏe
- Sức khỏe tốt
- Trình độ học vấn/ chuyên môn
- Cao đẳng, đại học chuyên ngành công nghệ thông tin
- Trình độ ngoại ngữ
- Đọc hiểu tài liệu chuyên ngành công nghệ thông tin
- Năng lực, kỹ năng
- Biết lập trình ngôn ngữ C#, MVC, Jquery, SQL Server, Telerik Kendo
- Tư duy logic, phân tích tốt
- Khả năng làm việc nhóm hoặc làm việc độc lập
- Khả năng làm việc áp lực cao
- Ham học hỏi để phát triển bản thân
- Ưu tiên
- Kinh nghiệm lập trình dự án ERP
- Biết kế toán
- Biết sử dụng Telerik Kendo
- Biết lập trình mobile (Android, IOS)
- Điều kiện làm việc:
- Số ngày làm việc trong tuần: Từ thứ 2 đến thứ 7 (thứ 7 làm buổi sáng)
- Máy móc, thiết bị: được trang bị laptop hoặc desktop làm việc tùy theo tính chất công việc
- Các chế độ hỗ trợ khác theo chính sách chung của công ty
- 14624279', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_135, N'TP. Hồ Chí Minh', 1);
END

-- Job #136: CÔNG VIỆC: MOBILE DEVELOPER (Công ty R2S)
DECLARE @CId_136 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty R2S');
IF @CId_136 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CÔNG VIỆC: MOBILE DEVELOPER' AND CompanyID = @CId_136)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CÔNG VIỆC: MOBILE DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Loại hình công việc: Toàn thời gian', N'YÊU CẦU ỨNG VIÊN:
- Đơn vị quản lý: Công ty Cổ Phần R2S', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_136, N'TP. Hồ Chí Minh', 1);
END

-- Job #137: JAVA BACK-END DEVELOPER (Công ty R2S)
DECLARE @CId_137 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty R2S');
IF @CId_137 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'JAVA BACK-END DEVELOPER' AND CompanyID = @CId_137)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'JAVA BACK-END DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Số lượng: 04', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên các khối ngành CNTT, Khoa học máy tính,...
- Nắm vững kiến thức nền tảng (OOP, Cấu trúc dữ liệu, Thuật toán,...)
- Có kiến thức về lập trình Java
- Có kiến thức về Spring Boot framework, Restful API
- Đã từng làm với ít nhất một Database: SQL Server, MySQL
- Hiểu biết về ORM và Hibernate/JPA', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_137, N'TP. Hồ Chí Minh', 1);
END

-- Job #138: FLUTTER MOBILE DEVELOPER (Công ty R2S)
DECLARE @CId_138 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty R2S');
IF @CId_138 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'FLUTTER MOBILE DEVELOPER' AND CompanyID = @CId_138)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'FLUTTER MOBILE DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Số lượng: 02', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên các khối ngành CNTT, Khoa học máy tính,...
- Có kiến thức về lập trình Dart và Flutter
- Có kiến thức về lập trình Android là một lợi thế', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_138, N'TP. Hồ Chí Minh', 1);
END

-- Job #139: WEB FRONT-END DEVELOPER (Công ty R2S)
DECLARE @CId_139 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty R2S');
IF @CId_139 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'WEB FRONT-END DEVELOPER' AND CompanyID = @CId_139)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'WEB FRONT-END DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Số lượng: 02', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên các khối ngành CNTT, Khoa học máy tính,...
- Hiểu biết vững chắc về HTML5, CSS3, JavaScript/TypeScript
- Có kiến thức về ReactJS
- Sử dụng được tool quản lý source code: Git', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_139, N'TP. Hồ Chí Minh', 1);
END

-- Job #140: FULL STACK JAVA WEB DEVELOPER (Công ty R2S)
DECLARE @CId_140 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty R2S');
IF @CId_140 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'FULL STACK JAVA WEB DEVELOPER' AND CompanyID = @CId_140)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'FULL STACK JAVA WEB DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Số lượng: 02', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên các khối ngành CNTT, Khoa học máy tính,...
- Hiểu biết về HTML5, CSS3, JavaScript
- Có kiến thức về Spring Boot/Thymeleaf
- Đã từng làm với ít nhất một Database: SQL Server, MySQL
- Hiểu biết về ORM và Spring Data JPA
- Sử dụng được tool quản lý source code: Git', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_140, N'TP. Hồ Chí Minh', 1);
END

-- Job #141: BUSINESS ANALYST (Công ty R2S)
DECLARE @CId_141 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty R2S');
IF @CId_141 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'BUSINESS ANALYST' AND CompanyID = @CId_141)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'BUSINESS ANALYST', N'MÔ TẢ CÔNG VIỆC:
- Số lượng: 02

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Tham gia các dự án thực tế tại R2S, học hỏi các công nghệ/framework phổ biến.
- Cơ hội làm việc tại R2S hoặc được giới thiệu vào các công ty phần mềm đối tác.
- Được đánh giá và xác nhận thực tập sau khi kết thúc.
- Cơ hội phát triển bản thân và làm việc cùng các chuyên gia giàu kinh nghiệm trong ngành CNTT.
- NƠI LÀM VIỆC
- 99 Lê Văn Việt, Phường Tân Phú, Quận 9, Thủ Đức, TP. Hồ Chí Minh
- 14624273', N'YÊU CẦU ỨNG VIÊN:
- Biết mô hình hóa quy trình bằng sơ đồ
- Sử dụng được công cụ hỗ trợ BA (Balsamiq, Figma, Jira)
- Biết về UX/UI
- Có khả năng giao tiếp tốt
- Sinh viên đã/sắp tốt nghiệp chuyên ngành CNTT, Toán Tin, Khoa học máy tính, Kỹ thuật phần mềm, Điện tử viễn thông,...
- Nắm vững kiến thức Lập trình hướng đối tượng (OOP)
- Có thể làm việc full-time từ thứ 2 đến thứ 6 (trường hợp sinh viên bận học một vài buổi sẽ được xem xét).
- Ham học hỏi, nhiệt huyết, sẵn sàng đối mặt với thử thách trong các dự án phần mềm lớn.
- Tuân thủ kỷ luật & có trách nhiệm với công việc.
- Ưu tiên ứng viên có khả năng đọc hiểu tiếng Anh tốt.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_141, N'TP. Hồ Chí Minh', 1);
END

-- Job #142: INTERSHIP/ .NET DEVELOPER (Công ty HQSoft)
DECLARE @CId_142 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty HQSoft');
IF @CId_142 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'INTERSHIP/ .NET DEVELOPER' AND CompanyID = @CId_142)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'INTERSHIP/ .NET DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Tham gia xây dựng, phát triển eSales và sản phẩm khác trên nền tảng ASP.NET MVC, Ext.NET
- Tìm hiểu và phát triển sản phẩm theo yêu cầu của khách hàng
- Tham gia vào các dự án đang triển khai của công ty (DMS, nRetail)', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3 -4 chuyên ngành CNTT – phần mềm
- Có kiến thức C#, Javascript, ASP.NET MVC hoặc VB.NET Winform
- Có kiến thức về Entity Framework, Web API, Ext.Net là một lợi thế
- Cơ sở dữ liệu: MS SQL Server (có thể thiết kế và tối ưu hóa là lợi thế)
- Có thể việc độc lập hoặc theo nhóm, chịu được áp lực cao
- Có khả năng nghiên cứu, áp dụng công nghệ mới
- Hòa đồng, thân thiện với mọi người
- Tiếng Anh đọc hiểu tài liệu chuyên ngành', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_142, N'TP. Hồ Chí Minh', 1);
END

-- Job #143: BUSINESS ANALYST (Công ty HQSoft)
DECLARE @CId_143 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty HQSoft');
IF @CId_143 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'BUSINESS ANALYST' AND CompanyID = @CId_143)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'BUSINESS ANALYST', N'MÔ TẢ CÔNG VIỆC:
- Lên kế hoạch tìm kiếm, thu hút các đối tác ở Việt Nam và các quốc gia tiềm năng trong khu vực để đề xuất thiết lập quan hệ hợp tác đối tác kinh doanh lĩnh vực công nghệ giải pháp hệ thống phân phối. Trong giai đoạn đầu được sự hướng dẫn của trưởng bộ phận để làm việc
- Chịu trách nghiệm về số lượng đối tác hợp tác đề xuất theo từng thị trường cụ thể theo sự phân công của trưởng bộ phận
- Sắp xếp và tham gia các cuộc họp giữa Trưởng phòng Phát triển Kinh doanh (BDM) với đối tác để giới thiệu những sản phẩm của công ty.
- Xử lý các vấn đề liên quan đến thủ tục, hợp đồng hợp tác và các giấy tờ liên quan.
- Duy trì chăm sóc và phát triển các mối quan hệ với các đối tác hiện tại và tương lai
- Quản lý, theo dõi và báo cáo tiến trình triển khai kế hoạch kinh doanh đối tác theo định kỳ.
- Phân tích, đánh giá hiệu quả triển khai kênh đối tác theo từng đối tác.
- Tham gia phụ trách và hỗ trợ trong các hoạt động liên quan đến event, hội thảo ... với đối tác; tham gia hỗ trợ một số hoạt động khác của bộ phận Marketing.
- Phụ trách phát triển, cải tiến và cập nhật kênh Đối tác trên Website cũng như các trang mạng xã hội của công ty để tăng độ truyền thông.
- Hiểu và nắm vững quy trình, nghiệp vụ, kỹ thuật các dự án được phân công.
- Hướng dẫn, hỗ trợ và tư vấn khách hàng trong quá trình sử dụng hệ thống
- Tiếp nhận và xử lý các vấn đề phát sinh từ Khách hàng
- Ghi nhận đầy đủ và rõ ràng các yêu cầu đã hỗ trợ khách hàng vào hệ thống Helpdesk.
- Cùng team xây dựng các quy trình kiểm tra data hằng ngày/tuần/tháng cho từng dự án
- Thống kê, làm tài liệu hướng dẫn các vấn đề thường xuyên hỗ trợ, đề xuất giải pháp tối ưu hệ thống.
- Duy trì sự liên kết, hỗ trợ qua lại giữa các thành viên trong nhóm, với nhóm khác
- Thích nghi tốt với môi trường làm việc theo nhóm, tôn trọng các thành viên và giúp đỡ lẫn nhau để đạt được các giá trị cao nhất cho đội nhóm.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3 -4 chuyên ngành CNTT – phần mềm.
- Có kiến thức, hiểu biết tốt về các xu hướng công nghệ số và cách tiếp cận khách hàng/đối tác.
- Khả năng giao tiếp, thuyết phục khách hàng tốt
- Tiếng anh giao tiếp tốt, đọc hiểu tài liệu phục vụ công việc tốt.
- Sử dụng tốt các công cụ hỗ trợ tìm kiếm.
- Có khả năng chịu được áp lực công việc tốt.
- 3) CUSTOMER SERVICE
- Sinh viên năm 3-4 hoặc tốt nghiệp CĐ/ĐH- Chuyên ngành liên quan CNTT
- Biết về cơ sở dữ liệu và viết báo cáo (ưu tiên SQL, Stimulsoft) là một lợi thếCó tinh thần trách nhiệm cao
- Làm việc nhóm tốt
- Tinh thần học hỏi và cầu tiến cao', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_143, N'TP. Hồ Chí Minh', 1);
END

-- Job #144: TESTER (Công ty HQSoft)
DECLARE @CId_144 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty HQSoft');
IF @CId_144 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'TESTER' AND CompanyID = @CId_144)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'TESTER', N'MÔ TẢ CÔNG VIỆC:
- Tìm hiểu và phân tích các yêu cầu của dự án được phân công
- Xây dựng các trường hợp kiểm thử trên các ứng dụng web, di động và các công cụ nội bộ của công ty.
- Thực hiện kiểm thử (test execution) theo các kịch bản đã tạo.
- Thực hiện ghi nhận lỗi, phối hợp với phòng phát triển tìm nguyên nhân để sửa lỗi
- Thực hiện báo cáo tiến độ kiểm thử cho trưởng dự án
- Được đào tạo nâng cao các kỹ năng về Quản lý chất lượng theo các quy trình chuyên nghiệp và áp dụng vào thực tế.
- Hiểu và nắm vững quy trình, nghiệp vụ, kỹ thuật các dự án được phân công.
- Tiếp nhận và xử lý các yêu cầu hỗ trợ Khách hàng từ Customer Supporter: check báo cáo, update/delete data, fix bug (script), test lỗi, test hotfix, tối ưu performance, update hotfix...
- Cung cấp đầy đủ thông tin xử lý task cho Customer Supporter (CS) để CS phản hồi khách hàng
- Lên kế hoạch và ngân sách cho các hoạt marketing theo mục tiêu kinh doanh đã được BGĐ đề ra.
- Quản lý hệ thống kênh Marketing của Công ty (Fanpage, Website, Linkedin, Email...)
- Viết và post bài về sản phẩm và các sự kiện, hoạt động của công ty và cập nhật lên các kênh liên quan.
- Phối hợp với các bộ phận khác để gia tăng độ nhận diện thương hiệu và thực thực các hoạt động marketing được giao
- Phân tích dữ liệu marketing để định hình chiến lược marketing trong tương lai
- Chịu trách nhiệm tổ chức nghiên cứu thị trường, thăm dò nhu cầu khách hàng và đề xuất các phương án marketing mới nhằm nâng cao hiệu quả của hoạt động marketing.
- Phối hợp triển khai với các đối tác về marketing theo các dự án hoặc yêu cầu thực tế của từng sự kiện, hoạt động.
- MKT phục vụ Channel Partner (Kênh đối tác):
- Lập kế hoạch và triển khai tiếp cận đối tác mục tiêu thông qua các kênh truyền thông thích hợp.
- Lập kế hoạch và triển khai các hoạt động marketing cùng đối tác nước ngoài (bao gồm ngân sách, tiến độ công việc...)
- Đầu mối triển khai công việc cùng đối tác trong các hoạt động truyền thông, marketing
- Tham gia các cuộc họp định kỳ với đối tác, phối kết hợp với đối tác để đánh giá hiệu quả các hoạt động marketing theo kế hoạch triển khai
- Lập kế hoạch và chịu trách nhiệm về nội dung, quản lý và phát triển các hoạt động trên Digital marketing (thống nhất nội dung thông tin, hình ảnh, nhận diện thương hiệu cùng đối tác).

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thích hợp với bạn trẻ yêu công nghệ, thích thử thách trong công việc và nhanh chóng nâng cao năng lực, phát huy tối đa năng lực bản thân và đặc biệt nhiều cơ hội thăng tiến.
- Được tư vấn, định hướng về career-path rõ ràng
- Tham gia các chương trình đào tạo nội bộ nâng cao năng lực tại công ty.
- Làm việc trong môi trường năng động, cởi mở. Học hỏi và phát triển cùng đồng nghiệp tài năng và nhiệt huyết.
- Lương + thưởng dự án + thưởng kết quả công việc + các chế độ phúc lợi của công ty (ngày lễ Tết theo nhà nước, ngày lễ của công ty,...)
- Lương tháng 13.
- Tham gia BHXH theo quy định Pháp luật.
- Khám sức khỏe định kỳ hàng năm.
- Thưởng lễ, tết, sinh nhật .....
- Các hoạt động như Team building gắn kết thành viên, nghỉ mát hàng năm và nhiều sự kiện nội bộ tại công ty.
- Sau quá trình thực tập hoặc tham gia làm Cộng tác viên tại HQSOFT đều được đóng mộc xác nhận của công ty.
- 14615758', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức về kiểm thử tự động, kiểm thử tích hợp
- Có hiểu biết về quy trình phát triển phần mềm và kiểm thử phần mềm
- Khả năng tuy duy tốt, chủ động trong công việc, có tinh thần trách nhiệm cao
- Khả năng làm việc và giao tiếp tốt với đồng nghiệp
- Có khả năng làm việc độc lập và theo nhóm
- 5) TECHNICAL SUPPORTER
- Kinh nghiệm từ 1 năm trở lên
- Nam/Nữ_ Tốt nghiệp CĐ/ĐH- Chuyên ngành liên quan CNTT
- Biết về cơ sở dữ liệu và viết báo cáo (ưu tiên SQL, Stimulsoft)
- Có tinh thần trách nhiệm cao
- Làm việc nhóm tốt
- Tinh thần học hỏi và cầu tiến cao
- 6) MARKETING
- Kiến thức Marketing bao gồm Marketing truyền thống và Digital Marketing như SEO và các phương tiện truyền thông xã hội
- Có kiến thức, hiểu biết tốt về các xu hướng công nghệ số và cách tiếp cận khách hàng/đối tác.
- Sử dụng thành thạo phần mềm MS Office, phần mềm Marketing và công cụ SEO
- Có hiểu biết về ngành FMCG, FnB, dược phẩm ... là một lợi thế
- Có khả năng chịu được áp lực công việc tốt.
- Yêu cầu các kỹ năng tốt về tiếng Anh. Đặc biệt về kỹ năng viết và tiếng Anh giao tiếp cũng như khả năng thuyết phục khách hàng / đối tác', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_144, N'TP. Hồ Chí Minh', 1);
END

-- Job #145: JAVA BACK-END DEVELOPER (Công ty R2S)
DECLARE @CId_145 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty R2S');
IF @CId_145 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'JAVA BACK-END DEVELOPER' AND CompanyID = @CId_145)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'JAVA BACK-END DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- SỐ LƯỢNG: 8', N'YÊU CẦU ỨNG VIÊN:
- Nắm vững kiến thức nền tảng (OOP, cấu trúc dữ liệu, thuật toán,..)
- Có kiến thức về lập trình Java
- Có kiến thức về Spring boot framework, Restful API
- Đã từng làm với ít nhất một Database: SQL Server, MySQL, Oracle...
- Hiểu biết về ORM và Hibernate/JPA', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_145, N'TP. Hồ Chí Minh', 1);
END

-- Job #146: FLUTTER DEVELOPER (Công ty R2S)
DECLARE @CId_146 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty R2S');
IF @CId_146 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'FLUTTER DEVELOPER' AND CompanyID = @CId_146)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'FLUTTER DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- SỐ LƯỢNG: 8', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức về lập trình Dart và Flutter
- Có kiến thức về lập trình Android là một lợi thế', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_146, N'TP. Hồ Chí Minh', 1);
END

-- Job #147: WEB FRONT-END DEVELOPER (Công ty R2S)
DECLARE @CId_147 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty R2S');
IF @CId_147 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'WEB FRONT-END DEVELOPER' AND CompanyID = @CId_147)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'WEB FRONT-END DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- SỐ LƯỢNG: 10', N'YÊU CẦU ỨNG VIÊN:
- Hiểu biết vững chắc về HTML5, CSS3 và JavaScript
- Có kiến thức về ReactJS
- Sử dụng được tool quản lý source code: Git', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_147, N'TP. Hồ Chí Minh', 1);
END

-- Job #148: FULL STACK JAVA WEB DEVELOPER (Công ty R2S)
DECLARE @CId_148 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty R2S');
IF @CId_148 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'FULL STACK JAVA WEB DEVELOPER' AND CompanyID = @CId_148)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'FULL STACK JAVA WEB DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- SỐ LƯỢNG: 10', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên các khối ngành CNTT, khoa học máy tính,...
- Hiểu biết về HTML5, CSS3 và JavaScript
- Có kiến thức về Spring MVC/Spring Boot
- Đã từng làm với ít nhất một Database: SQL Server, MySQL, Oracle...
- Hiểu biết về ORM và Hibernate/JPA
- Sử dụng được tool quản lý source code: Git', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_148, N'TP. Hồ Chí Minh', 1);
END

-- Job #149: BUSINESS ANALYST (Công ty R2S)
DECLARE @CId_149 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty R2S');
IF @CId_149 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'BUSINESS ANALYST' AND CompanyID = @CId_149)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'BUSINESS ANALYST', N'MÔ TẢ CÔNG VIỆC:
- SỐ LƯỢNG: 4

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được tham gia trải nghiệm các dự án tại R2S, học hỏi các công nghệ/framework phổ biến cho các dự án CNTT hiện nay.
- Có cơ hội làm việc tại R2S hoặc được giới thiệu vào làm tại các công ty phần mềm đối tác.
- Được đánh giá và xác nhận thực tập sau khi kết thúc.
- Cơ hội phát triển bản thân và làm việc cùng các chuyên gia giỏi nhất giàu kinh nghiệm trong lĩnh vực công nghệ thông tin.
- 14615754', N'YÊU CẦU ỨNG VIÊN:
- Biết mô hình hóa quy trình bằng sơ đồ
- Biết cách sử dụng công cụ hỗ trợ BA (Balsamiq, Figma, Jira)
- Biết về UX/UI
- Có khả năng giao tiếp
- ĐIỀU CHUNG
- Là sinh viên đã/sắp tốt nghiệp chuyên ngành Công nghệ thông tin, Toán tin, Khoa học máy tính, Kỹ thuật phần mềm, Điện tử viễn thông… hoặc các chuyên ngành có liên quan.
- Nắm vững kiến thức cơ bản về Lập trình hướng đối.
- Có thể làm việc full-time từ thứ 2 đến thứ 6 (trường hợp sinh viên còn vướng bận việc học một vài buổi sẽ được xem xét từng trường hợp cụ thể)
- Ham học hỏi, máu lửa, nhiệt huyết, sẵn sàng chinh chiến đối đầu với thử thách khó khăn tại các dự án phần mềm lớn. Tuân thủ kỷ luật & có trách nhiệm với công việc.
- Ưu tiên ứng viên có khả năng đọc hiểu tiếng Anh tốt.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_149, N'TP. Hồ Chí Minh', 1);
END

-- Job #150: Developer/System Engineer: (Công ty LẠC VIỆT)
DECLARE @CId_150 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty LẠC VIỆT');
IF @CId_150 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Developer/System Engineer:' AND CompanyID = @CId_150)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Developer/System Engineer:', N'Trao đổi chi tiết khi phỏng vấn.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp hoặc thực tập sinh ĐH/CĐ chuyên ngành CNTT, Khoa học máy tính hoặc điện tử viễn thông.
- Yêu thích, tìm tòi, học hỏi kinh nghiệm.
- Kiên nhẫn, không ngại khó, có trách nhiệm với bản thân và công việc.
- Giao tiếp cởi mở, có nhận thức xã hội.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_150, N'TP. Hồ Chí Minh', 1);
END

-- Job #151: Sale/Designer/Marketing: (Công ty LẠC VIỆT)
DECLARE @CId_151 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty LẠC VIỆT');
IF @CId_151 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Sale/Designer/Marketing:' AND CompanyID = @CId_151)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Sale/Designer/Marketing:', N'Trao đổi chi tiết khi phỏng vấn.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp ĐH/CĐ chuyên ngành Tiếp thị/Quản trị kinh doanh/Tài chính kế toán/Quản lý công nghiệp.
- Yêu thích đọc viết, trình bày.
- Giao tiếp cởi mở, có nhận thức xã hội.
- Thể hiện trách nhiệm với bản thân và xã hội.
- 14609197', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_151, N'TP. Hồ Chí Minh', 1);
END

-- Job #152: Vị trí kỹ thuật ép kính màn hình: (Công ty DI ĐỘNG VIỆT)
DECLARE @CId_152 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty DI ĐỘNG VIỆT');
IF @CId_152 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Vị trí kỹ thuật ép kính màn hình:' AND CompanyID = @CId_152)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Vị trí kỹ thuật ép kính màn hình:', N'Trao đổi chi tiết khi phỏng vấn.', N'YÊU CẦU ỨNG VIÊN:
- Thành thạo Ép kính/Cảm ứng màn hình thẳng tất cả các dòng.
- Ép kính màn hình cong tất cả các dòng. Chủ yếu dòng Samsung.
- Ép cổ: Chủ yếu các dòng Iphone & một số màn hình Samsung.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_152, N'TP. Hồ Chí Minh', 1);
END

-- Job #153: Vị trí kỹ thuật thay thế linh kiện: (Công ty DI ĐỘNG VIỆT)
DECLARE @CId_153 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty DI ĐỘNG VIỆT');
IF @CId_153 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Vị trí kỹ thuật thay thế linh kiện:' AND CompanyID = @CId_153)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Vị trí kỹ thuật thay thế linh kiện:', N'MÔ TẢ CÔNG VIỆC:
- Thay thế linh kiện các dòng máy Iphone, Ipad, Samsung,…
- Chạy lại phần mềm các dòng máy.', N'Tốt nghiệp chuyên ngành CNTT hoặc tương đương.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_153, N'TP. Hồ Chí Minh', 1);
END

-- Job #154: Vị trí tiếp đón khách hàng: (Công ty DI ĐỘNG VIỆT)
DECLARE @CId_154 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty DI ĐỘNG VIỆT');
IF @CId_154 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Vị trí tiếp đón khách hàng:' AND CompanyID = @CId_154)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Vị trí tiếp đón khách hàng:', N'MÔ TẢ CÔNG VIỆC:
- Chủ động tiếp đón khách hàng.
- Dắt xe, phát thẻ xe cho khách.
- Giám sát an ninh tại khu vực kinh doanh, đảo bảo an toàn về hàng hóa, phương tiện (xe) của khách hàng đến giao dịch.
- Giao nhận hàng hóa theo yêu cầu của quản lý (không bắt buộc).', N'YÊU CẦU ỨNG VIÊN:
- Nam từ 18 – 55 tuổi
- Giọng nói rõ ràng, dễ nghe
- Vui vẻ, thân thiện, lịch sự
- 14609188', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_154, N'TP. Hồ Chí Minh', 1);
END

-- Job #155: LẬP TRÌNH WEB DEVELOPER (TẬP ĐOÀN VIỆT ÚC TUYỂN DỤNG)
DECLARE @CId_155 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'TẬP ĐOÀN VIỆT ÚC TUYỂN DỤNG');
IF @CId_155 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'LẬP TRÌNH WEB DEVELOPER' AND CompanyID = @CId_155)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'LẬP TRÌNH WEB DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- • Tham gia lập trình phát triển ứng dụng bằng web và ứng dụng desktop
- • Lập trình các ứng dụng theo ngôn ngữ ASP.NET, Ajax, .Net, C# or VB
- • Làm việc với các đồng nghiệp cho những phần việc liên quan', N'YÊU CẦU ỨNG VIÊN:
- • Tốt nghiệp đại học trở lên chuyên ngành CNTT.
- • Có kiến thức về lập trình hướng đối tượng.
- • Thành thạo ngôn ngữ lập trình ASP.NET Web Form/MVC, Ajax, C#, Web Services, MVC, WEB API, Entity Framework, JavaScript, jQuery etc.
- • Có kinh nghiệm lập trình web với MS SQL Server, Crystal Report hoặc MS SSRS', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_155, N'TP. Hồ Chí Minh', 1);
END

-- Job #156: LẬP TRÌNH MOBILE DEVELOPER (TẬP ĐOÀN VIỆT ÚC TUYỂN DỤNG)
DECLARE @CId_156 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'TẬP ĐOÀN VIỆT ÚC TUYỂN DỤNG');
IF @CId_156 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'LẬP TRÌNH MOBILE DEVELOPER' AND CompanyID = @CId_156)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'LẬP TRÌNH MOBILE DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- • Tham gia phát triển các dự án mobile đa nền tảng (Android, IOS)
- • Sử dụng công cụ XCode, ngôn ngữ lập trình Swift (hoặc trên Xamarin - C#)
- • Làm việc với cơ sở dữ liệu (MS SQL, MySQL…)
- • Làm việc với các server API (JSON, XML)
- • Nghiên cứu, xây dựng phương án, lập trình, thử nghiệm và tối ưu kết quả các bài toán AI thuộc các lĩnh vực xử lý ảnh và các lĩnh vực khác
- • Nghiên cứu, tìm hiểu và cập nhật công nghệ mới.', N'YÊU CẦU ỨNG VIÊN:
- • Tốt nghiệp đại học trở lên chuyên ngành CNTT.
- • Hiểu biết tốt về OOP và có thể học nhanh công nghệ mới.
- • Thành thục với Web service, REST APIs, xử lý JSON/XML là một lợi thế
- • Có kinh nghiệm sử dụng source control: Git, SVN
- • Có khả năng đọc hiểu tài liệu kỹ thuật (tiếng việt, tiếng anh)
- • Có khả năng làm việc độc lập và làm việc theo nhóm
- • Có tinh thần lãnh đạo bản thân (trách nhiệm, trung thực, học hỏi liên tục)
- 3. LẬP TRÌNH AI
- • Tốt nghiệp đại học trở lên chuyên ngành CNTT.
- • Có kiến thức/kinh nghiệm thực tế trong lĩnh vực AI
- • Sử dụng tốt ngôn ngữ lập trình C#, Python, C++…
- • Có khả năng đọc hiểu tài liệu kỹ thuật (tiếng việt, tiếng anh)
- • Có khả năng làm việc độc lập và làm việc theo nhóm
- • Có trách nhiệm, cẩn thận, chịu được áp lực công việc.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_156, N'TP. Hồ Chí Minh', 1);
END

-- Job #157: LẬP TRÌNH SQL DEVELOPER (TẬP ĐOÀN VIỆT ÚC TUYỂN DỤNG)
DECLARE @CId_157 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'TẬP ĐOÀN VIỆT ÚC TUYỂN DỤNG');
IF @CId_157 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'LẬP TRÌNH SQL DEVELOPER' AND CompanyID = @CId_157)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'LẬP TRÌNH SQL DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- • Hỗ trợ phát triển các dự án của công ty (ERP, CRM, Data Warehouse, Mobile và Logistic…).
- • Hỗ trợ tìm hiểu các công nghệ mới đáp ứng nhu cầu của công ty.
- • Thực hiện chế độ lập kế hoạch và báo cáo công việc theo quy định.
- • Thực hiện các nhiệm vụ khác theo sự phân công của Quản lý trực tiếp.
- • Thiết kế các hệ thống điều khiển đóng mở valve, relay, sensor…
- • Các hệ thống quan trắc môi trường, thu thập dữ liệu…
- • Ứng dụng các công nghệ IoT, smart factory….', N'YÊU CẦU ỨNG VIÊN:
- • Tốt nghiệp đại học trở lên chuyên ngành CNTT.
- • Có nền tảng kiến thức về mảng cở sở dữ liệu (CSDL).
- • Có kiến thức/kinh nghiệm với một trong các hệ quản trị CSDL quan hệ SQL…
- • Có khả năng tạo view, stored proc, function và các database objects khác
- • Có khả năng sử dụng các công cụ làm báo cáo Crystal report, MS BI…
- • Ham học hỏi, có khả năng truyền đạt tốt và làm việc theo nhóm.
- 5. ĐIỀU KHIỂN TỰ ĐỘNG (PLC/SCADA)
- • Tốt nghiệp đại học trở lên chuyên ngành CNTT.
- • Có kiến thức về PLC, SCADA, vi xử lý và các giải pháp tự động công nghiệp
- • Tiếng Anh: Đọc, hiểu tiếng anh kỹ thuật chuyên ngành
- • Ham học hỏi, có khả năng truyền đạt tốt và làm việc theo nhóm.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_157, N'TP. Hồ Chí Minh', 1);
END

-- Job #158: NETWORK ADMINISTRATOR (TẬP ĐOÀN VIỆT ÚC TUYỂN DỤNG)
DECLARE @CId_158 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'TẬP ĐOÀN VIỆT ÚC TUYỂN DỤNG');
IF @CId_158 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NETWORK ADMINISTRATOR' AND CompanyID = @CId_158)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NETWORK ADMINISTRATOR', N'MÔ TẢ CÔNG VIỆC:
- • Quản lý, kiểm tra thường xuyên máy chủ, hệ thống máy tính, thiết bị mạng để đảm bảo sự ổn định của thiết bị và hoạt động của mạng
- • Quản lý hệ thống, dịch vụ do máy chủ điều hành để đảm bảo thực hiện các chính sách bảo mật và bảo mật của toàn hệ thống
- • Cài đặt, định cấu hình và sửa lỗi ứng dụng & lỗi hệ thống
- • Tạo giải pháp / tài liệu/ báo cáo theo yêu cầu của quản lý.
- • Quản trị, giám sát hệ thống Vmware
- • Quản trị , giám sát hệ thống Lưu trữ SAN, NAS
- • Quản trị , giám sát hệ thống Network, Switch, router
- • Quản trị, vận hành hệ thống AD, DNS local, DNS Public
- • Quản trị, giám sát hệ thống bảo mật', N'YÊU CẦU ỨNG VIÊN:
- • Tốt nghiệp chuyên ngành CNTT hoặc hoặc tương đương.
- • Ưu tiên ứng viên có chứng chỉ CCNA, MCSA
- • Tiếng Anh giao tiếp cơ bản
- • Có kinh nghiệm về máy chủ Linux, Windows, SQL.,
- • Có kiến thức về Mạng, LAN/WAN, Linux và Window Server
- • Sẵn sàng làm thêm ngoài giờ khi công ty yêu cầu
- • Có kinh nghiệm quản trị mạng cho SAP ERP là một lợi thế', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_158, N'TP. Hồ Chí Minh', 1);
END

-- Job #159: SAP ABAP DEVELOPER (TẬP ĐOÀN VIỆT ÚC TUYỂN DỤNG)
DECLARE @CId_159 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'TẬP ĐOÀN VIỆT ÚC TUYỂN DỤNG');
IF @CId_159 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SAP ABAP DEVELOPER' AND CompanyID = @CId_159)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SAP ABAP DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- • Chịu trách nhiệm lập trình ABAP cho dự án SAP của Tập đoàn, thực hiện unit test chức năng, báo cáo phát triển báo cáo theo yêu cầu của người dùng.
- • Phối hợp cùng team triển khai SAP để tiếp nhận yêu cầu nghiệp vụ, là cầu nối về yêu cầu chức năng và kỹ thuật giữa Tập đoàn và Đơn vị tư vấn
- • Tham gia xây dựng bộ tài liệu Blueprint, Master data
- • Tham gia đào tạo Key user, End user
- • Thiết kế và phát triển các tính năng mới
- • Các nhiệm vụ khác do Trưởng phòng phân công
- • Phối hợp cùng team triển khai SAP để tiếp nhận yêu cầu nghiệp vụ, là cầu nối về yêu cầu chức năng và kỹ thuật giữa Tập đoàn và Đơn vị tư vấn.
- • Tham gia xây dựng bộ tài liệu Blueprint, Master data.
- • Tham gia đào tạo Key user, End user.
- • Tham gia cấu hình hệ thống phần mềm SAP ERP
- • Hỗ trợ đào tạo người dùng sử dụng hệ thống phần mềm SAP ERP
- • Xử lý các vấn đề phát sinh trong quá trình sử dụng SAP ERP
- • Các nhiệm vụ khác do Trưởng phòng phân công

QUYỀN LỢI ĐƯỢC HƯỞNG:
- • Chính sách đãi ngộ tốt: lương tháng 13, thưởng lễ, thưởng năm, 100% công tác phí
- • Môi trường làm việc chuyên nghiệp
- • Cơ hội thăng tiến cao trong công việc
- • Được đào tạo tại công ty và tham gia các khóa học bên ngoài
- THÔNG TIN LIÊN HỆ
- ► VĂN PHÒNG TẬP ĐOÀN VIỆT – ÚC
- Phòng 304 tòa nhà Lancaster, số 22 – 22 bis Lê Thánh Tôn, P. Bến Nghé, Quận 1, TPHCM
- 14584697', N'YÊU CẦU ỨNG VIÊN:
- • Tốt nghiệp đại học trở lên - chuyên ngành CNTT phần mềm
- • Ưu tiên: có chứng chỉ ABAP
- • Ít nhất 2 năm kinh nghiệm lập trình SAP. Có kiến thức cơ bản về phân hệ SD, FICO, MM
- • Lập trình viên ABAP
- • Modules: MM, FICO, SD, PP, QM, PM...
- • Biết các ngôn ngữ khác là một lợi thế: ASP.NET, C#, Java, Oracle and SQL Server.
- 8. SAP USER SUPPORT
- • Tốt nghiệp Đại học/Cao đẳng các chuyên ngành có liên quan
- • Có kinh nghiệm hoặc kiến thức về một trong các mảng: Tài chính, Kế toán, Mua hàng, Bán hàng, Quản lý kho, Nhân sự tiền lương, Sản xuất (MM, FICO, SD, PP, QM, PM)…của SAP ERP
- • Trình độ Tiếng Anh tốt: đọc hiểu tài liệu chuyên ngành. QUYỀN LỢI KHI GIA NHẬP TẬP ĐOÀN VIỆT - ÚC', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_159, N'TP. Hồ Chí Minh', 1);
END

-- Job #160: NHÂN VIÊN LẬP TRÌNH iOS_02 Nam/Nữ (Cty TNHH HQSoft tuyển dụng)
DECLARE @CId_160 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Cty TNHH HQSoft tuyển dụng');
IF @CId_160 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN LẬP TRÌNH iOS_02 Nam/Nữ' AND CompanyID = @CId_160)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN LẬP TRÌNH iOS_02 Nam/Nữ', N'MÔ TẢ CÔNG VIỆC:
- Phát triển các giải pháp bán hàng, ứng dụng (Mobile App) trên thiết bị di động (iOS) tích hợp với hệ thống DMS, ERP.', N'Tốt nghiệp chuyên ngành CNTT hoặc tương đương.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_160, N'TP. Hồ Chí Minh', 1);
END

-- Job #161: NHÂN VIÊN TƯ VẤN TRIỂN KHAI TEAM BÁO CÁO (REPORTER)_01 Nam (Cty TNHH HQSoft tuyển dụng)
DECLARE @CId_161 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Cty TNHH HQSoft tuyển dụng');
IF @CId_161 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN TƯ VẤN TRIỂN KHAI TEAM BÁO CÁO (REPORTER)_01 Nam' AND CompanyID = @CId_161)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN TƯ VẤN TRIỂN KHAI TEAM BÁO CÁO (REPORTER)_01 Nam', N'MÔ TẢ CÔNG VIỆC:
- Phát triển báo cáo trên nền tảng stimulsoft, Crystal Report, BI -DevExpress.', N'YÊU CẦU ỨNG VIÊN:
- Có ít nhấttừ 1 – 2 năm kinh nghiệm.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_161, N'TP. Hồ Chí Minh', 1);
END

-- Job #162: NHÂN VIÊN/THỰC TẬP SINH TESTER_01 Nam/Nữ (Cty TNHH HQSoft tuyển dụng)
DECLARE @CId_162 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Cty TNHH HQSoft tuyển dụng');
IF @CId_162 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN/THỰC TẬP SINH TESTER_01 Nam/Nữ' AND CompanyID = @CId_162)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN/THỰC TẬP SINH TESTER_01 Nam/Nữ', N'MÔ TẢ CÔNG VIỆC:
- Thực hiện kiểm thử (test execution) theo các kịch bản đã tạo', N'YÊU CẦU ỨNG VIÊN:
- 6. FUNCTIONAL SUPPORTER (CALL CENTER)_02 Nam/Nữ', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_162, N'TP. Hồ Chí Minh', 1);
END

-- Job #163: NHÂN VIÊN SALES & MARKETING ASIAN/THỰC TẬP _01 Nam (Cty TNHH HQSoft tuyển dụng)
DECLARE @CId_163 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Cty TNHH HQSoft tuyển dụng');
IF @CId_163 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN SALES & MARKETING ASIAN/THỰC TẬP _01 Nam' AND CompanyID = @CId_163)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN SALES & MARKETING ASIAN/THỰC TẬP _01 Nam', N'MÔ TẢ CÔNG VIỆC:
- Làm việc trực tiếp với các đối tác nước ngoài: hỗ trợ về mặt sales & marketing khu vực Đông Nam Á.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệpCĐ/ĐH các chuyên ngành liên quan.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_163, N'TP. Hồ Chí Minh', 1);
END

-- Job #164: NHÂN VIÊN SALES_01 Nam/Nữ (Cty TNHH HQSoft tuyển dụng)
DECLARE @CId_164 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Cty TNHH HQSoft tuyển dụng');
IF @CId_164 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN SALES_01 Nam/Nữ' AND CompanyID = @CId_164)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN SALES_01 Nam/Nữ', N'MÔ TẢ CÔNG VIỆC:
- Tham gia xây dựng, phát triển eSales và sản phẩm khác trên nền tảng ASP.NET MVC, Ext.NET.
- Phát triển các giải pháp bán hàng, ứng dụng (Mobile App) trên thiết bị di động (android/iOS) tích hợp với hệ thống DMS, ERP.
- Tìm hiểu các nghiệp vụ liên quan đến dự án đang phụ trách làm báo cáo hoặc các sản phẩm của công ty như eSales App, eSales Cloud…
- Xây dựng các tài liệu kỹ thuật để hướng dẫn phát triển báo cáo: Crystal Report, Stimulsoft, Dashboard, Power BI, quy ước (Convention) …
- Xây dựng tài liệu phát triển báo cáo chuẩn/đặc thù cho các dự án.
- Thực hiện phát triển báo cáo dựa trên mẫu/tài liệu từ trưởng nhóm.
- Tham gia các buổi họp với khách hàng cùng quản lý dự án.
- Báo cáo tình hình/tiến độ công việc cho trưởng nhóm.
- Gửi các đề xuất liên quan chất lượng dự án cho trưởng nhóm (nếu có).
- Bổ sung kiến thức về kỹ thuật công nghệ và các chuyên ngành khác liên quan đến nghiệp vụ, sản phẩm của công ty.
- Tìm hiểu và phân tích các yêu cầu của dự án
- Xây dựng các trường hợp kiểm thử trên các ứng dụng web, di động và các công cụ nội bộ của công ty.
- Thực hiện kiểm thử (test execution) theo các kịch bản đã tạo.
- Thực hiện ghi nhận lỗi, phối hợp với phòng phát triển tìm nguyên nhân để sửa lỗi
- Thực hiện báo cáo tiến độ kiểm thử cho trưởng dự án
- Được đào tạo nâng cao các kỹ năng về Quản lý chất lượng theo các quy trình chuyên nghiệp và áp dụng vào thực tế.
- Hỗ trợ giải đáp các yêu cầu về nghiệp vụ của sản phẩm đang cung cấp cho khách hàng.
- Tư vấn khách hàng khi có những yêu cầu cần thay đổi mới.
- Làm và chỉnh sửa báo cáo trên sản phẩm
- Kiểm tra số liệu trên hệ thống đảm bảo data chính xác
- Làm việc trực tiếp với các đối tác khu vực nước ngoài: hỗ trợ về mặt Sales và MKT khu vực ASIAN
- Tìm kiếm các đối tác khu vực ASIAN
- Tìm kiếm các Lead (khách hàng) cho các đối tác ở khu vực ASIAN
- Kết hợp với các đối tác khu vực ASIAN xây dựng kế hoạch MKT: làm việc với các kênh truyền thông, event tại khu vực ASIAN
- Phân tích đối thủ cạnh tranh khu vực ASIAN: website, Mạng xã hội
- Dịch bài tiếng việt sang tiếng Anh
- Các công việc khác do quản lý yêu cầu.
- Tìm kiếm khách hàng tiềm năng
- Tư vấn các giải pháp phần mềm DMS/ERP
- Chăm sóc khách hàng cũ và phát triển khách hàng mới.
- Thực hiện các kế hoạch để đạt được mục tiêu kinh doanh
- Báo cáo kết quả công việc với Quản lý

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Lương bổng cạnh tranh, lương tháng 13 và thưởng theo kết quả công việc.Các chế độ phúc lợi, BHXH theo Luật lao động quy định
- Cơ hội huấn luyện, đào tạo chuyên môn nâng cao nghiệp vụ và kỹ thuật.
- Đồng nghiệp, Môi trường làm việc hiện đại, năng động, thân thiện và cởi mở.
- Các hoạt động như team building gắn kết thành viên, nghỉ mát hàng năm và sự kiện nội bộ tại cty, hội nhóm thể thao như cầu lông, đá banh, …
- Ø Ứng tuyển:
- ------------------------------------------------------------------------------------------------------------------------
- LẬP TRÌNH VIÊN .NET
- Lương bổng cạnh tranh, lương tháng 13 và thưởng theo kết quả công việc. Các chế độ phúc lợi, BHXH theo Luật lao động quy định
- Cơ hội huấn luyện, đào tạo chuyên môn nâng cao nghiệp vụ và kỹ thuật.
- Đồng nghiệp, môi trường làm việc hiện đại, năng động, thân thiện và cởi mở.
- Các hoạt động như team building gắn kết thành viên, nghỉ mát hàng năm và sự kiện nội bộ tại công ty, hội nhóm thể thao như cầu lông, đá banh,…
- ------------------------------------------------------------------------------------------------------------------------
- THỰC TẬP SINH LẬP TRÌNH ANDROID/IOS
- Lương bổng cạnh tranh, lương tháng 13 và thưởng theo kết quả công việc. Các chế độ phúc lợi, BHXH theo Luật lao động quy định
- Cơ hội huấn luyện, đào tạo chuyên môn nâng cao nghiệp vụ và kỹ thuật.
- Đồng nghiệp, môi trường làm việc hiện đại, năng động, thân thiện và cởi mở.
- Các hoạt động như team building gắn kết thành viên, nghỉ mát hàng năm và sự kiện nội bộ tại công ty, hội nhóm thể thao như cầu lông, đá banh,…
- ------------------------------------------------------------------------------------------------------------------------
- NHÂN VIÊN TƯ VẤN TRIỂN KHAI TEAM BÁO CÁO (REPORTER)
- Lương bổng cạnh tranh, lương tháng 13 và thưởng theo kết quả công việc. Các chế độ phúc lợi, BHXH theo Luật lao động quy định
- Cơ hội huấn luyện, đào tạo chuyên môn nâng cao nghiệp vụ và kỹ thuật.
- Đồng nghiệp, môi trường làm việc hiện đại, năng động, thân thiện và cởi mở.
- Các hoạt động như team building gắn kết thành viên, nghỉ mát hàng năm và sự kiện nội bộ tại công ty, hội nhóm thể thao như cầu lông, đá banh,…
- --------------------------------------------------------------------------------------------------------------------
- TESTER
- Lương bổng cạnh tranh, lương tháng 13 và thưởng theo kết quả công việc. Các chế độ phúc lợi, BHXH theo Luật lao động quy định
- Cơ hội huấn luyện, đào tạo chuyên môn nâng cao nghiệp vụ và kỹ thuật.
- Đồng nghiệp, môi trường làm việc hiện đại, năng động, thân thiện và cởi mở.
- Các hoạt động như team building gắn kết thành viên, nghỉ mát hàng năm và sự kiện nội bộ tại công ty, hội nhóm thể thao như cầu lông, đá banh,…
- --------------------------------------------------------------------------------------------------------------------
- FUNCTIONAL SUPPORTER
- Lương bổng cạnh tranh, lương tháng 13 và thưởng theo kết quả công việc. Các chế độ phúc lợi, BHXH theo Luật lao động quy định
- Cơ hội huấn luyện, đào tạo chuyên môn nâng cao nghiệp vụ và kỹ thuật.
- Đồng nghiệp, môi trường làm việc hiện đại, năng động, thân thiện và cởi mở.
- Các hoạt động như team building gắn kết thành viên, nghỉ mát hàng năm và sự kiện nội bộ tại công ty, hội nhóm thể thao như cầu lông, đá banh,…
- --------------------------------------------------------------------------------------------------------------------
- SALES & MARKETING ASIAN
- Lương bổng cạnh tranh, lương tháng 13 và thưởng theo kết quả công việc. Các chế độ phúc lợi, BHXH theo Luật lao động quy định
- Cơ hội huấn luyện, đào tạo chuyên môn nâng cao nghiệp vụ và kỹ thuật.
- Đồng nghiệp, môi trường làm việc hiện đại, năng động, thân thiện và cởi mở.
- Các hoạt động như team building gắn kết thành viên, nghỉ mát hàng năm và sự kiện nội bộ tại công ty, hội nhóm thể thao như cầu lông, đá banh,…
- --------------------------------------------------------------------------------------------------------------------
- NHÂN VIÊN SALES PHẦN MỀM
- Lương bổng cạnh tranh, lương tháng 13 và thưởng theo kết quả công việc. Các chế độ phúc lợi, BHXH theo Luật lao động quy định
- Cơ hội huấn luyện, đào tạo chuyên môn nâng cao nghiệp vụ và kỹ thuật.
- Đồng nghiệp, môi trường làm việc hiện đại, năng động, thân thiện và cởi mở.
- Các hoạt động như team building gắn kết thành viên, nghỉ mát hàng năm và sự kiện nội bộ tại công ty, hội nhóm thể thao như cầu lông, đá banh,…
- Sinh viên đăng ký ứng tuyển tại đây', N'YÊU CẦU ỨNG VIÊN:
- KHÔNG cần kinh nghiệm
- Nam/Nữ tốt nghiệp ĐH/CĐ chuyên ngành về CNTT- Phần mềm.
- Có kinh nghiệm C#, Javascript, ASP.NET hoặc VB.NET Winform.
- Có kinh nghiệm về Entity Framework, Web API, Ext.Net là một lợi thế.
- Cơ sở dữ liệu: MS SQL Server (có thể thiết kế và tối ưu hóa là lợi thế).
- Có thể việc độc lập hoặc theo nhóm, chịu được áp lực cao.
- Có khả năng nghiên cứu, áp dụng công nghệ mới.
- Hòa đồng, thân thiện với mọi người.
- Tiếng Anh đọc hiểu tài liệu chuyên ngành.
- KHÔNG cần kinh nghiệm
- Nam/nữ tốt nghiệp CĐ/ĐH chuyên ngành CNTT- phần mềm
- Cơ sở dữ liệu: MS SQL Server, SQLite.
- Có kinh nghiệm về Web API, Xamarin, Cordova, Ionic là một lợi thế.
- Có thể làm việc độc lập hoặc theo nhóm, chịu áp lực cao, có thể làm việc ngoài giờ.
- Khả năng nghiên cứu, học hỏi ứng dụng công nghệ mới.
- Tiếng Anh đọc hiểu tài liệu chuyên ngành
- Hòa đồng, thân thiện với mọi người.
- Tốt nghiệp CĐ/ĐH trở lên – có Chuyên ngành về CNTT.
- Kinh nghiệm 01 năm ở vị trí tương đương.
- Có kiến thức về Cơ sở dữ liệu (SQL Server; Crystal Report, Stimulsoft…).
- Có khả năng chịu áp lực công việc
- Có hiểu biết về quy trình phát triển phần mềm và kiểm thử phần mềm
- Khả năng tuy duy tốt, chủ động trong công việc, có tinh thần trách nhiệm cao
- Khả năng làm việc và giao tiếp tốt với đồng nghiệp
- Có khả năng làm việc độc lập và theo nhóm
- KHÔNG cần kinh nghiệm
- Nam/Nữ_ Tốt nghiệp Đại học- Chuyên ngành liên quan CNTT
- Biết về cơ sở dữ liệu và viết báo cáo  (ưu tiên SQL, Stimulsoft)
- Có tinh thần trách nhiệm cao
- Làm việc nhóm tốt
- Tinh thần học hỏi và cầu tiến cao
- Nam tốt nghiệp CĐ/ĐH các chuyên ngành
- KHÔNG cần kinh nghiệm
- Thành thạo 4 kỹ năng Tiếng anh (Nghe- nói- đọc- viết)
- Khả năng tìm kiếm thông tin bằng Tiếng anh
- Hòa đồng, biết cách giao tiếp, hoạt ngôn
- Có khả năng đi công tác trong và ngoài nước.
- Nam/nữ Tốt nghiệp CĐ/ĐH
- KHÔNG cần kinh nghiệm
- Ngoại hình xinh xắn đối với ứng viên nữ. Ngoại hình dễ nhìn đối với nam.
- Lanh lợi, hoạt bát
- Chịu khó, ham học hỏi
- Thật thà, kỹ tính
- Tiếng Anh lưu loát, sử dụng thông thạo word và excel
- Có khả năng đi công tác.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_164, N'TP. Hồ Chí Minh', 1);
END

-- Job #165: Web Developer (Java / JavaScript / NodeJS / ReactJS) (Công ty TNHH Công nghệ VIHAT tuyển dụng)
DECLARE @CId_165 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Công nghệ VIHAT tuyển dụng');
IF @CId_165 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Web Developer (Java / JavaScript / NodeJS / ReactJS)' AND CompanyID = @CId_165)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Web Developer (Java / JavaScript / NodeJS / ReactJS)', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phát triển các sản phẩm của công ty theo yêu cầu của khách hàng và của ban giám đốc.
- Được làm việc và học hỏi cùng với team nhiều kinh nghiệm.
- Cơ hội trải nghiệm và ứng dụng nhiều công nghệ mới trong sản phẩm.
- Chi tiết công việc khác trao đổi trực tiếp khi phỏng vấn.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Làm việc trong môi trường năng động, chuyên nghiệp có nhiều cơ hội thăng tiến.
- Thưởng theo dự án của công ty, lương tháng 13, hưởng chế độ ngày lễ, ngày phép.
- Được đóng BHXH, BHYT, BHTN.
- Được hưởng các chính sách phúc lợi theo quy định của công ty.
- Team building, đá bóng hàng tuần, company trip hàng năm.
- Thời gian: Từ thứ 2 đến thứ 7 (Thứ 7 làm việc xen kẽ).
- Địa điểm: 231 Chu Văn An, phường 26, quận Bình Thạnh, TP Hồ Chí Minh.
- Số lượng cần tuyển: 1
- Số lượng hồ sơ cần lấy: 10
- --------------------------------------------------------------------------------------------------------------------------------', N'YÊU CẦU ỨNG VIÊN:
- Đại Học, Cao Đẳng chuyên ngành.
- Tối thiểu 1 NĂM kinh nghiệm.
- Có khả năng xử lý tình huống tốt, cẩn thận, trách nhiệm cao trong công việc.
- Đam mê lập trình, tư duy tốt, chịu khó tìm tòi học hỏi.
- Có kinh nghiệm NodeJS / ReactJS.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_165, N'TP. Hồ Chí Minh', 1);
END

-- Job #166: Tester (Công ty TNHH Công nghệ VIHAT tuyển dụng)
DECLARE @CId_166 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Công nghệ VIHAT tuyển dụng');
IF @CId_166 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Tester' AND CompanyID = @CId_166)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Tester', N'MÔ TẢ CÔNG VIỆC:
- - Tham gia phát triển các sản phẩm của công ty theo yêu cầu của khách hàng và của ban giám đốc.
- - Xây dựng các kế hoạch thử nghiệm cho các dự án phát triển phần mềm.
- - Thiết kế test case cho việc kiểm thử hệ thống.
- - Hoàn thành các công việc được phân công.
- - Chi tiết công việc khác trao đổi trực tiếp khi phỏng vấn.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- - Làm việc trong môi trường rất năng động, chuyên nghiệp có nhiều cơ hội thăng tiến. Thưởng theo dự án của công ty, lương tháng 13, hưởng chế độ ngày lễ, ngày phép.
- - Được đóng BHXH, BHYT, BHTN. Được hưởng các chính sách phúc lợi theo quy định của công ty.
- --------------------------------------------------------------------------------------------------------------------------------', N'YÊU CẦU ỨNG VIÊN:
- - Có hiểu biết căn bản về Kiểm thử
- - Có khả năng làm việc nhóm và phân tích - xử lý tình huống tốt, cẩn thận, trách nhiệm cao trong công việc.
- - Tư duy tốt, chịu khó tìm tòi học hỏi và không ngại gian khó trong công việc.
- - Năng động, hoà đồng với đồng nghiệp.
- - Có thể sử dụng căn bản SQL Server là một lợi thế.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_166, N'TP. Hồ Chí Minh', 1);
END

-- Job #167: Thực tập sinh Mobile & Web Developer (Công ty TNHH Công nghệ VIHAT tuyển dụng)
DECLARE @CId_167 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Công nghệ VIHAT tuyển dụng');
IF @CId_167 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Mobile & Web Developer' AND CompanyID = @CId_167)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Mobile & Web Developer', N'MÔ TẢ CÔNG VIỆC:
- Phát triển các sản phẩm theo yêu cầu của công ty, khách hàng
- Thực hiện theo quy trình làm việc của công ty và khách hàng
- Đảm bảo tiến độ, chất lượng công việc và báo cáo thường xuyên tới quản lý
- Tuân thủ nghiêm ngặt các quy định, lịch trình đối với công ty và khách hàng
- - Tìm kiếm thông tin khác hàng, tương tác khơi gợi nhu cầu về dịch vụ tạo ứng dụng trên di động và phần mềm CRM cho doanh nghiệp.
- - Hẹn gặp trực tiếp hoặc tư vấn online về các sản phẩm dịch vụ của công ty.
- - Hỗ trợ khách hàng hoàn thiện HĐ và các thủ tục đăng ký sử dụng dịch vụ.
- - Tham gia các hội thảo, sự kiến do công ty tổ chức hoặc các hội thảo tương tự…

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Làm việc trong môi trường năng động, chuyên nghiệp có nhiều cơ hội thăng tiến.
- Cung cấp trang thiết bị đầy đủ để phục vụ công việc.
- Được đóng BHXH, BHYT, BHTN.
- Được hưởng các chính sách phúc lợi theo quy định của công ty.
- Nghỉ lễ & đi du lịch hàng năm đầy đủ.
- Được đào tạo, nâng cao nghiệp vụ thường xuyên.
- Số lượng cần tuyển: Không giới hạn
- Số lượng hồ sơ cần lấy: 20
- --------------------------------------------------------------------------------------------------------------------------------
- - Giá trị hợp đồng cao, chính sách hoa hồng hấp dẫn theo từng hợp đồng, có thưởng năm theo doanh số nếu đạt KPI.
- - Tham gia vào việc đào tạo/ training tùy theo nhu cầu công việc.
- - Tham gia hoạt động thể thao, workshop, tổ chức sinh nhật, teambuilding, du lịch theo quý, năm.
- - Môi trường 9X vui vẻ, hòa đồng, thân thiện.', N'YÊU CẦU ỨNG VIÊN:
- Có hiểu biết sâu sắc về lập trình hướng đối tượng
- có kinh nghiệm lập trình Android/IOS hoặc React-Native
- Ứng viên gửi các đường link tham khảo các ứng dụng đã xây dựng trên AppStore và Google Play(nếu có)
- Khả năng làm việc độc lập và kỹ năng làm việc nhóm, chịu được áp lực cao
- - Có 1 năm kinh nghiệm kinh doanh
- - Ưu tiên ứng viên có kiến thức về các sản phẩm CNTT, phần mềm … sẽ được training khi tiếp nhận công việc.
- - Đam mê công việc kinh doanh, nhiệt huyết, ham học hỏi.
- Ứng viên: có xe máy, laptop
- Thu nhập:
- Thu nhập không giới hạn, trung bình từ 10 triệu trở lên
- Bao gồm lương căn bản (5 -7tr) và hoa hồng kinh doanh (5 – 10% ) trên tổng giá trị hợp đồng mang về.
- --------------------------------------------------------------------------------------------------------------------------------', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_167, N'TP. Hồ Chí Minh', 1);
END

-- Job #168: tuyển dụng: Nhân viên KẾ TOÁN CÔNG NỢ (Công ty TNHH Công nghệ VIHAT tuyển dụng)
DECLARE @CId_168 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Công nghệ VIHAT tuyển dụng');
IF @CId_168 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'tuyển dụng: Nhân viên KẾ TOÁN CÔNG NỢ' AND CompanyID = @CId_168)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'tuyển dụng: Nhân viên KẾ TOÁN CÔNG NỢ', N'MÔ TẢ CÔNG VIỆC:
- Nhận hợp đồng kinh tế của các bộ phận
- Kiểm tra nội dung, các điều khoản trong hợp đồng có liên quan đến điều khoản thanh toán.
- Đối soát số liệu với Khách Hàng/Nhà Cung Cấp
- Theo dõi, nhận đề nghị xác nhận, kiểm tra công nợ với khách hàng, nhà cung cấp
- Theo dõi tình hình thanh toán của Khách Hàng/Nhà Cung Cấp khi trả tiền tách các khoản nợ theo hợp đồng, theo hoá đơn bán hàng.
- Đôn đốc và trực tiếp tham gia thu hồi nợ với các khoản công nợ khó đòi, nợ lâu, và các khoản công nợ trả trước cho nhà cung cấp đã quá thời hạn nhận dịch vụ
- Báo cáo công việc với Trưởng Phòng, Ban Giám Đốc
- Các công việc liên quan khi có yêu cầu của cấp trên.
- Sẽ được đào tạo
- Viết nội dung quảng cáo ( Google, Facebook … ).
- Viết bài trên website/blog/fanpage, truyền thông báo chí viết bài PR, kịch bản chatbot, kịch bản phễu marketing và nội dung email marketing.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Lương cơ bản:  6.000.000 – 7.000.0000 (Thỏa thuận trong buổi phỏng vấn)
- Thưởng: Nếu đạt KIP của phòng
- Được làm việc trong môi trường năng động, chuyên nghiệp, thỏa sức sáng tạo.
- Được tham gia đầy đủ các chế độ Bảo hiểm y tế, Bảo hiểm xã hội, Bảo hiểm thất nghiệp theo quy định của nhà nước (Cty hỗ trợ 100%)
- Được đào tạo chuyên sâu nghiệp vụ chuyên môn, kỹ năng trong công việc
- Được hưởng đầy đủ các chế độ đãi ngộ phúc lợi hàng năm của công ty như du lịch, thưởng ngày lễ, tết,…
- Có cơ hội thăng tiến lên vị trí chuyên môn
- - Được đào tạo và phát triển toàn bộ kỹ năng marketing không chỉ riêng content
- - Thưởng theo KPIs của dự án, làm việc trong môi trường 9x sáng tạo, năng động.
- - Tham gia Team Building của Team 2 tháng 1 lần, Team Building của Công Ty 3 tháng 1 lần
- - Company Trip hàng năm
- - Lương tháng 13, thưởng lễ, và nghỉ phép theo quy định của nhà nước.
- - Bảo hiểm đầy đủ ( BHXH, BHYT …) theo quy định
- - Tham gia các khóa học phát triển năng lực bản thân cũng như kỹ năng chuyên môn theo từng ngày', N'YÊU CẦU ỨNG VIÊN:
- Nhanh nhẹ, hoạt bát và yêu thích công việc thường xuyên phải trao đổi với khách hàng.
- Có máy tính xách tay để làm việc.
- Ưu tiên các ứng viên đã có kinh nghiệm đối soát, kế toán, quản trị, chăm sóc khách hàng.
- Sử dụng thành thạo ứng dụng tin học văn phòng: Word, Excel.
- Độ tuổi: 9X hoặc vừa tốt nghiệp hoặc trong thời gian thực tập có thể làm việc full time tại công ty.
- --------------------------------------------------------------------------------------------------------------------------------
- Vị trí: CONTENT MARKETING
- – Chân thành, nhiệt tình, chịu khó
- – Năng động, ham học hỏi, linh hoạt, sáng tạo và có năng khiếu viết.
- – Yêu thích viết lách, chia sẻ & mạng xã hội
- – Sáng tạo, có khả năng nắm bắt xu hướng kịp thời
- – Có kinh nghiệm ít nhất 6 tháng trong lĩnh vực marketing
- – Trách nhiệm với công việc là yếu tố quan trọng
- - Có laptop
- - Độ tuổi 9x
- --------------------------------------------------------------------------------------------------------------------------------', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_168, N'TP. Hồ Chí Minh', 1);
END

-- Job #169: Nhân viên marketing tập sự/intern (Công ty TNHH Công nghệ VIHAT tuyển dụng)
DECLARE @CId_169 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH Công nghệ VIHAT tuyển dụng');
IF @CId_169 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên marketing tập sự/intern' AND CompanyID = @CId_169)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên marketing tập sự/intern', N'MÔ TẢ CÔNG VIỆC:
- Viết Bài SEO + SEO Từ khóa lên top Google- Được Training
- FB Marketing- Được Training
- Google AdsWord- Được Training
- Lên ý tưởng và viết Content Bán hàng Facebook- Được Training
- Tư duy đóng góp phát triển quảng cáo
- Chịu khó học hỏi và chịu được áp lực
- Nhanh nhẹn, tích cực trong công việc
- Trung thực, năng động, cầu tiến, có trách nhiệm trong công việc
- Chi tiết công việc sẽ được trao đổi cụ thể trong buổi phỏng vấn

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Lương, thưởng theo năng lực, bao gồm: lương cứng từ 3,500,000- 5,000,000 đồng, thưởng theo doanh số; hiệu quả marketing và phụ cấp. Trao đổi cụ thể trong buổi phỏng vấn
- Làm việc trong môi trường trẻ, năng động, chuyên nghiệp. Định hướng trở thành trưởng nhóm, quản lý bộ phận.
- Thành viên của dự án khởi nghiệp với nhiều thách thức: Dự án về thương mại sản phẩm, dịch vụ và phát triển ứng dụng điện thoại dành cho xe ô tô
- MUCAR là một dự án thuộc công ty TNHH VIHAT (Vihat.vn). Quy mô công ty 80+ nhân viên, hoạt động 3 lĩnh vực chính:
- + Esms.vn: giải pháp CSKH/Marketing qua tin nhắn, nhạc chờ điện thoại
- + Terrapp.vn: Tạo ứng dụng điện thoại di động trong 10 phút, tạo ứng dụng điện thoại theo yêu cầu khách hàng
- + Mucar.vn: sản phẩm & dịch vụ, ứng dụng điện thoại dành cho người đi xe ô tô
- Tham gia BHXH, BHYT, BHTN đầy đủ theo quy định của công ty
- Tham gia các hoạt động tập thể thường niên do công ty tổ chức: Du lịch, sinh nhật, liên hoan, bóng đá, team-building
- Sinh viên đăng ký ứng tuyển tại đây', N'YÊU CẦU ỨNG VIÊN:
- Giới tính: Nam
- Sử dụng linh hoạt các mạng xã hội: Facebook, Google, Zalo…
- Định hướng phát triển nghề nghiệp theo hướng Marketing
- Có khả năng/tố chất quản lý đội nhóm, làm việc team-work', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_169, N'TP. Hồ Chí Minh', 1);
END

-- Job #170: Kỹ thuật viên Onsite (Công ty TNHH MTV Dịch Vụ Viễn Thông Phương Nam (Đối tác độc quyền của FPT Telecom))
DECLARE @CId_170 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH MTV Dịch Vụ Viễn Thông Phương Nam (Đối tác độc quyền của FPT Telecom)');
IF @CId_170 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Kỹ thuật viên Onsite' AND CompanyID = @CId_170)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Kỹ thuật viên Onsite', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ kỹ thuật tại nhà khách hàng
- Xử lý các lỗi liên quan đến:
+ Kết nối internet.
+ Email.
+ Mạng LAN, máy tính,..
+ Các thiết bị di động (Smart phone, Ipad…), smart TV… không thể kết nối internet hoặc không thể sử dụng các ứng dụng, dịch vụ trên internet.
+ IP camera.
+ Truyền hình FPT.
- Lắp đặt truyền hình FPT (dịch vụ truyền hình thông qua giao thức kết nối Internet băng thông rộng).
- Xử lý thông tin, hỗ trợ kỹ thuật cho các bộ phận trong nội bộ Công ty .

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mức lương: 7 – 10 triệu
- Mức lương và thu nhập hấp dẫn.
- Chế độ khen thưởng nhân viên xuất sắc và phúc lợi phong phú, nghỉ mát, hoạt động thề thao, team building,…
- Môi trường làm việc thân thiện, chuyên nghiệp
- Hỗ trợ làm việc tại khu vực gần nhà.
- Cơ hội đào tạo, phát triển và thăng tiến.
- Các Chế độ theo Luật lao động hiện hành và các phúc lợi theo quy định của Công ty.
- Thuộc biên chế công ty TNHH MTV DV Viễn thông Phương Nam (Đối tác độc quyền của FPT Telecom).', N'YÊU CẦU ỨNG VIÊN:
- Trình độ: Cao đẳng, Đại học.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_170, N'TP. Hồ Chí Minh', 1);
END

-- Job #171: Kỹ thuật viên Indoor (Công ty TNHH MTV Dịch Vụ Viễn Thông Phương Nam (Đối tác độc quyền của FPT Telecom))
DECLARE @CId_171 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH MTV Dịch Vụ Viễn Thông Phương Nam (Đối tác độc quyền của FPT Telecom)');
IF @CId_171 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Kỹ thuật viên Indoor' AND CompanyID = @CId_171)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Kỹ thuật viên Indoor', N'MÔ TẢ CÔNG VIỆC:
- Xử lý các sự cố kỹ thuật liên quan đến dịch vụ Internet và Truyền hình IpTV tại nhà khách hàng
- Tư vấn, hướng dẫn khách hàng sử dụng tối ưu dịch vụ và khắc phục các sự cố đơn giản
- Ghi nhận những phản hồi trực tiếp của khách hàng và phối hợp với các bộ phận liên quan trong việc nâng cao chất lượng dịch   vụ của công ty

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mức lương: 7 – 10 triệu
- Mức lương và thu nhập hấp dẫn.
- Chế độ khen thưởng nhân viên xuất sắc và phúc lợi phong phú, nghỉ mát, hoạt động thề thao, team building,…
- Môi trường làm việc thân thiện, chuyên nghiệp
- Hỗ trợ làm việc tại khu vực gần nhà.
- Cơ hội đào tạo, phát triển và thăng tiến.
- Các Chế độ theo Luật lao động hiện hành và các phúc lợi theo quy định của Công ty.
- Thuộc biên chế công ty TNHH MTV DV Viễn thông Phương Nam (Đối tác độc quyền của FPT Telecom).', N'YÊU CẦU ỨNG VIÊN:
- Trình độ: Cao đẳng, Đại học.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_171, N'TP. Hồ Chí Minh', 1);
END

-- Job #172: Kỹ thuật viên Điều hành (Công ty TNHH MTV Dịch Vụ Viễn Thông Phương Nam (Đối tác độc quyền của FPT Telecom))
DECLARE @CId_172 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH MTV Dịch Vụ Viễn Thông Phương Nam (Đối tác độc quyền của FPT Telecom)');
IF @CId_172 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Kỹ thuật viên Điều hành' AND CompanyID = @CId_172)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Kỹ thuật viên Điều hành', N'MÔ TẢ CÔNG VIỆC:
- Giám sát, đôn đốc tiến độ khảo sát, triển khai, bảo trì… các dịch vụ viễn thông của FPT Telecom
- Giám sát, hỗ trợ, đôn đốc tiến độ của đội xử lý sự cố.
- Thống kê các lỗi khảo sát, triển khai, bảo trì của đối tác.
- Kiểm soát việc sử dụng cổng, tích tuyến, hoàn ứng biên bản nghiệm thu và vật tư, chuẩn hóa cơ sở dữ liệu.
- Gửi đề nghị cắm card, rút card, điều chuyển card, lắp IES, điều chuyển hạ tầng để phù hợp nhu cầu thực tế khách hàng.
- Xem xét, đánh giá, tư vấn Ban Giám Đốc về tình trạng khai thác hạ tầng, có kế hoạch đầu tư phát triển hạ tầng thích hợp.
- Phối hợp xử lý thông tin, hỗ trợ kỹ thuật và các vấn đề liên quan cho các bộ phận trong công ty.
- Xử lý các công việc phát sinh khác theo chỉ đạo của BGĐ/trưởng.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mức lương: 7 – 10 triệu
- Mức lương và thu nhập hấp dẫn.
- Chế độ khen thưởng nhân viên xuất sắc và phúc lợi phong phú, nghỉ mát, hoạt động thề thao, team building,…
- Môi trường làm việc thân thiện, chuyên nghiệp
- Hỗ trợ làm việc tại khu vực gần nhà.
- Cơ hội đào tạo, phát triển và thăng tiến.
- Các Chế độ theo Luật lao động hiện hành và các phúc lợi theo quy định của Công ty.
- Thuộc biên chế công ty TNHH MTV DV Viễn thông Phương Nam (Đối tác độc quyền của FPT Telecom).', N'YÊU CẦU ỨNG VIÊN:
- Trình độ: Cao đẳng, Đại học.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_172, N'TP. Hồ Chí Minh', 1);
END

-- Job #173: NHÂN VIÊN KINH DOANH (VNPT TP. Hồ Chí Minh)
DECLARE @CId_173 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'VNPT TP. Hồ Chí Minh');
IF @CId_173 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN KINH DOANH' AND CompanyID = @CId_173)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN KINH DOANH', N'MÔ TẢ CÔNG VIỆC:
- Thực hiện tư vấn, tiếp thị và kinh doanh các dịch vụ Viễn thông – Công nghệ Thông tin (CNTT) của VNPT, bao gồm:
- Phát triển và kinh doanh các Dịch vụ số.
- Tư vấn và cung cấp Dịch vụ Băng rộng - Cố định.
- Phát triển thuê bao và kinh doanh Dịch vụ di động.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Hỗ trợ học việc: Mức hỗ trợ hấp dẫn từ 6.000.000 - 12.000.000 VNĐ/tháng trong thời gian đầu.
- Thu nhập: Lương và thưởng tính theo năng suất lao động thực tế, đảm bảo thu nhập cạnh tranh trên thị trường (lên đến 20 triệu đồng/tháng).
- Phúc lợi: Được đóng đầy đủ các loại bảo hiểm (BHXH, BHYT, BHTN,...) theo đúng quy định của pháp luật.', N'YÊU CẦU ỨNG VIÊN:
- Độ tuổi: Không quá 30 tuổi.
- Trình độ học vấn: * Tốt nghiệp hệ Trung cấp trở lên.
- Riêng ứng viên ứng tuyển mảng Kinh doanh Dịch vụ số: Yêu cầu tốt nghiệp hệ Cao đẳng trở lên.
- Ưu tiên: Các ứng viên tốt nghiệp chuyên ngành Quản trị Kinh doanh, Marketing, Kinh tế, CNTT.
- Kỹ năng: Có kỹ năng giao tiếp tốt, khả năng đàm phán và chốt sales hiệu quả.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_173, N'TP. Hồ Chí Minh', 1);
END

-- Job #174: Thực tập AI PROMPT ENGINEERING (Công ty VietJapan Partner)
DECLARE @CId_174 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VietJapan Partner');
IF @CId_174 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập AI PROMPT ENGINEERING' AND CompanyID = @CId_174)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập AI PROMPT ENGINEERING', N'MÔ TẢ CÔNG VIỆC:
- Tham gia thực tập với các nội dung liên quan đến lập trình PHP / React / Flutter.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Quá trình thực tập có hỗ trợ trợ cấp.
- Sau thời gian thực tập, sinh viên có thể được giới thiệu việc làm vào các công ty Công nghệ hoặc được nhận vào làm việc chính thức tại các bộ phận phù hợp trong hệ sinh thái VJP Group.
- Được trải nghiệm chương trình đào tạo theo chuẩn Nhật Bản, giúp nâng cao khả năng kỹ thuật chuyên môn.
- Được chú trọng phát triển các kỹ năng mềm quan trọng như: giao tiếp, kiến thức nghiệp vụ, kiến thức kinh doanh,...
- Công ty luôn tạo điều kiện và cơ hội để thực tập sinh phát triển bản thân, phát triển kỹ năng lãnh đạo và làm việc đội nhóm hiệu quả.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3-4
- ChatGPT, Cursor AI, Claude,…', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_174, N'TP. Hồ Chí Minh', 1);
END

-- Job #175: Lập trình PHP / React (Công ty VietJapan Partner)
DECLARE @CId_175 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VietJapan Partner');
IF @CId_175 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Lập trình PHP / React' AND CompanyID = @CId_175)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Lập trình PHP / React', N'MÔ TẢ CÔNG VIỆC:
- Lập trình PHP / React
- Lập trình PHP', N'YÊU CẦU ỨNG VIÊN:
- sinh viên năm 4 hoặc mới tốt nghiệp chưa có việc làm đang cư trú ở TP.HCM
- Nội dung: Lập trình PHP / React', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_175, N'TP. Hồ Chí Minh', 1);
END

-- Job #176: Fresher Developer (ServiceNow / Java / .NET) (Công ty DXC Technology)
DECLARE @CId_176 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty DXC Technology');
IF @CId_176 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Fresher Developer (ServiceNow / Java / .NET)' AND CompanyID = @CId_176)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Fresher Developer (ServiceNow / Java / .NET)', N'MÔ TẢ CÔNG VIỆC:
- ServiceNow (+Japanese) Freshers
- Java (+Japanese) Freshers
- NET (+Japanese) Freshers

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Tài khoản DXC Learning miễn phí để truy cập 2 triệu tài nguyên học tập và hơn 30.000 khóa học từ các nhà cung cấp uy tín như Udemy và Linkedin.
- Trợ cấp từ 5 triệu đến 7 triệu đồng tùy theo chương trình cụ thể.', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức cơ bản về CNTT
- Có khả năng tiếng Nhật', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_176, N'TP. Hồ Chí Minh', 1);
END

-- Job #177: Nhân viên lập trình (Trung Tâm Tin Học ĐH Khoa Học Tự Nhiên)
DECLARE @CId_177 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Trung Tâm Tin Học ĐH Khoa Học Tự Nhiên');
IF @CId_177 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên lập trình' AND CompanyID = @CId_177)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên lập trình', N'MÔ TẢ CÔNG VIỆC:
- Trung Tâm Tin Học hiện đang triển khai nhiều dự án phần mềm lớn cho các Sở Ban ngành thuộc các tỉnh như: Đồng Tháp, Vĩnh Long, Sóc Trăng, Bạc Liêu, Cà Mau, …Do đó Trung tâm Tin học cần tuyển dụng nhân sự với các yêu cầu như sau:
- Trung Tâm Tin Học – Trường Đại Học Khoa Học Tự Nhiên – Đại Học Quốc gia TP.HCM
- người
- Tham gia lập trình các dự án phần mềm về chuyển đổi số, chính quyền điện tử cho các tỉnh.
- Tham gia triển khai, tập huấn sử dụng cho các Sở Ban Ngành

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mức thu nhập thỏa thuận theo năng lực (từ 12 triệu đến 25 triệu)
- Thưởng theo hiệu quả công việc
- BHYT/BHXH và các phúc lợi khác
- Được đào tạo bổ sung các kiến thức còn yếu
- Môi trường làm việc năng động, được tham gia các dự án lớn.
- Công việc ổn định, lâu dài
- Hồ sơ ứng tuyển:
- Hạn chót nhận hồ sơ: Từ nay đến hết ngày 25/03/2023
- Các hồ sơ gửi sớm sẽ được ưu tiên, thời hạn nộp hồ sơ sẽ kết thúc ngay khi tuyển đủ số lượng cho vị trí, chỉ liên hệ với những ứng viên đạt yêu cầu.', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức và kỹ năng lập trình trên thiết bị di động với React-native
- Có kiến thức lập trình với ReactJS, HTML, Javascript, CSS
- Có kiến thức lập trình về NodeJs là một lợi thế
- Tốt nghiệp hoặc chuẩn bị tốt nghiệp Cao đẳng/ Đại học Công nghệ thông tin, Toán tin.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_177, N'TP. Hồ Chí Minh', 1);
END

-- Job #178: Kỹ sư CNTT làm việc tại Nhật Bản (Chương trình đào tạo) (Công ty KNOWLEDGE EDGE)
DECLARE @CId_178 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty KNOWLEDGE EDGE');
IF @CId_178 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Kỹ sư CNTT làm việc tại Nhật Bản (Chương trình đào tạo)' AND CompanyID = @CId_178)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Kỹ sư CNTT làm việc tại Nhật Bản (Chương trình đào tạo)', N'MÔ TẢ CÔNG VIỆC:
- Đào Tạo Tiếng Nhật tại VN
- Giới thiệu về ngôn ngữ, văn hóa và Nhật Bản
- Được đào tạo 1 Năm miễn phí tiếng nhật trung cấp => Tiếng nhật cao cấp
- Hỗ trợ chi phí sinh hoạt khi tham gia khóa đào tạo full time (5trVND)
- Đào Tạo Quản Trị Doanh Nghiệp tại VN
- Giới thiệu về nơi làm việc và những nhiệm vụ trong tương lai

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Công ty sẽ tổ chức buổi Career Talk Session để cung cấp đầy đủ thông tin cho ứng viên có nguyện vọng
- Được hỗ trợ toàn chi phí đào tạo, phỏng vấn , thủ tục khi sang Nhật.
- Có cơ hội làm việc tại các tập đoàn hàng đầu tại Nhật Bản như SONY, HONDA, KOBUTA ,RISONAGINKO…
- Chế độ lương thưởng và phúc lợi theo tiêu chuẩn và quy định giống với nhân lực Nhật Bản.
- Môi trường thực hành tiếng nước ngoài,tiếp xúc với đa văn hóa, dễ dàng nâng cao khả năng ngoại ngữ, phát triển kỹ năng mềm cho bản thân.', N'YÊU CẦU ỨNG VIÊN:
- Tiếp cận các phương pháp giải quyết vấn đề
- Đào Tạo Kỹ Thuật tại Japan
- Kiến thức nghiệp vụ cụ thể về thấu hiểu khách hàng
- Sự tiếp thu các kỹ năng cụ thể về thấu hiểu khách hàng và sự tuân thủ nguyên tắc
- Kiến thức chuyên sâu về công việc
- SV năm 3 với năm cuối chuyên ngành IT
- Có kiến thức nền tảng về công nghệ thông tin
- Sẵn sàng tham dự chương trình đào tạo của công ty tại Việt Nam và Nhật Bản
- Có mong muốn làm việc lâu dài tại Nhật Bản
- Có khả năng giao tiếp tiếng Anh ở mức khá/tốt, Tiếng Nhật N4 JLPT hoặc N3 tương đương trở lên.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_178, N'TP. Hồ Chí Minh', 1);
END

-- Job #179: Nhân viên mới tốt nghiệp (Thương mại điện tử / Bán hàng / Marketing) (Tập đoàn Huawei)
DECLARE @CId_179 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Tập đoàn Huawei');
IF @CId_179 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên mới tốt nghiệp (Thương mại điện tử / Bán hàng / Marketing)' AND CompanyID = @CId_179)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên mới tốt nghiệp (Thương mại điện tử / Bán hàng / Marketing)', N'MÔ TẢ CÔNG VIỆC:
- Huawei chào đón các bạn ứng viên mới ra trường với nhiều cơ hội ứng tuyển vào các vị trí thuộc khối ngành khác nhau:
- Vị trí bộ phận Thương mại điện tử: được đào tạo các kỹ năng liên quan đến việc vận hành brand trên sàn thương mại điện tử, phụ trách việc quản lý và mở shop online trên các sàn, xử lý các vấn đề liên quan đến chương trình khuyến mãi, hàng tồn v…v…
- Vị trí bộ phận sản phẩm: phụ trách 1 trong những công việc liên quan sản phẩm của Huawei như đào tạo sản phẩm cho nhân viên bán hàng, phân tích dữ liệu thị trường,
- Vị trí bộ phận bán hàng : phụ trách và được đào tạo các kỹ năng bán hàng, cách thức đàm phán với kênh khách hàng lẻ và khách hàng chuỗi, quản lý số bán và tồn kho, khai thác khách hàng tiềm năng.
- Vị trí bộ phận Marketing: phụ trách việc Livestream, quản lý KOL, hỗ trợ vận hành các trang mạng xã hội chính thức của Huawei (Facebook/ Instagram/ TikTok), soạn thảo content và các công việc PR khác.
- Chuyên Môn Của Bạn
- Tiếng Trung hoặc tiếng Anh (lưu loát 4 kỹ năng Nghe+ Nói + Đọc + Viết
- Tốt nghiệp chuyên ngành tiếng Anh, tiếng trung, marketing, kinh tế, quản trị kinh doanh
- Chịu được áp lực cao
- Cầu tiến, ham học, kiên trì
- Thích ứng tốt khác biệt văn hóa
- Cách thức liên hệ
- Do mới ra trường nên nhà tuyển dụng thông qua phỏng vấn để nắm bắt nguyện vọng, năng lực, tính cách ứng viên để bố trí công việc phù hợp.
- Tòa nhà Vincom Center,  72 Lê Thánh Tôn, Phường Bến Nghé,  Quận 1, TP.HCM

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mức lương: Đàm phán trực tiếp khi phỏng vấn
- Được bảo đảm chế độ bảo hiểm xã hội, bảo hiểm y tế theo luật định
- Được tham gia các hoạt động tập thể/ du lịch theo chế độ Công ty
- Cơ hội trở thành nhân viên chính thức', N'YÊU CẦU ỨNG VIÊN:
- Tiếng Anh/ Tiếng Trung
- Marketing /  PR  / Digital
- Livestream
- Sales', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_179, N'TP. Hồ Chí Minh', 1);
END

-- Job #180: NHÂN VIÊN KINH DOANH (Công ty TENDA)
DECLARE @CId_180 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TENDA');
IF @CId_180 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN KINH DOANH' AND CompanyID = @CId_180)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN KINH DOANH', N'MÔ TẢ CÔNG VIỆC:
- Tăng doanh số bán hàng và mức độ nhận biết của khách hàng về Tenda
- Duy trì mối quan hệ với khách hàng cũ (nhà phân phối, đại lý);
- Tìm kiếm, mở rộng các kênh phân phối sản phẩm mới;
- Xây dựng hình ảnh thương hiệu (kệ trưng bày sản phẩm, bảng hiệu, …);
- Giải quyết và báo cáo các vấn đề về sản phẩm nếu có phát sinh;
- Phân tích xu hướng thị trường và đối thủ cạnh tranh;
- Thực hiện các chế độ báo cáo ngày, tuần với giám đốc Công ty qua email, điện thoại.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Lương: Thỏa thuận theo năng lực
- Thưởng theo KPI đạt được
- Bảo hiểm đầy đủ theo quy định pháp luật Việt Nam hiện hành
- Môi trường để rèn luyện tiếng Anh   ​', N'YÊU CẦU ỨNG VIÊN:
- Kỹ năng cần thiết:
- Giao tiếp tốt
- Kĩ năng chăm sóc khách hàng
- Thích môi trường làm việc nhiều thử thách
- Học vấn và kinh nghiệm:
- Tốt nghiệp Cao Đẳng trở lên.
- Ít nhất 1 năm kinh nghiệm làm Sales thị trường, ưu tiên ngành về mạng, thiết bị điện tử
- Không ngại di chuyển. Sẵn sàng đi công tác tỉnh ở khu vực miền Bắc
- Giao tiếp tiếng Anh hoặc Tiếng trung cơ bản là lợi thế
- Khác:
- Nhạy bén với xu hướng thị trường
- Thái độ tốt với công việc', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_180, N'TP. Hồ Chí Minh', 1);
END

-- Job #181: THỰC TẬP VIÊN, NHÂN VIÊN (Phòng Đào tạo - Khảo thí HUTECH)
DECLARE @CId_181 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Phòng Đào tạo - Khảo thí HUTECH');
IF @CId_181 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'THỰC TẬP VIÊN, NHÂN VIÊN' AND CompanyID = @CId_181)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'THỰC TẬP VIÊN, NHÂN VIÊN', N'MÔ TẢ CÔNG VIỆC:
- Xây dựng và phát triển các hệ thống về giáo dục:
- Lập trình Web:
- BE: .Net, .NetCore...
- FE: Css,Html,Js,Jquery,Angular...
- Lập trình Desktop App:
- BE: .Net ,...
- FE: Devexpress,...
- Tham gia một số công việc chung của phòng.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được đào tạo kĩ năng chuyên môn và các kỹ năng mềm.
- Được tham gia vào các dự án lớn, mang tính cộng đồng.
- Phụ cấp tháng trên 3 triệu đối với thực tập viên.
- Thực tập viên có cơ hội cao trở thành nhân viên chính thức.
- Được tham gia các hoạt động của phòng.
- Thưởng lễ, tết, du lịch hàng năm, BHTY, BHXH và rất nhiều phúc lợi khác đối với nhân viên.', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức về OOP.
- Có kiến thức cơ bản về C#, .Net, .Net Core.
- Có kiến thức cơ bản về JavaScript, CSS, HTLM, jQuery,..
- Biết sử dụng Angular, Devexpress là một lợi thế., Microsoft, Trend Micro, Sophos, IBM, RSA, Splunk, Rapid7...
- Có khả năng tự học, tư duy logic.
- Nhanh nhẹn, nhiệt tình, trung thực, giao tiếp tốt.
- Cẩn thận, chính xác, nhiệt tình, năng động, có tinh thần trách nhiệm cao trong công việc.
- Chịu được áp lực từ công việc, sẵn sàng làm việc ngoài giờ khi công việc yêu cầu', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_181, N'TP. Hồ Chí Minh', 1);
END

-- Job #182: SOFTWARE DEVELOPER (Công ty Cổ phần Thế giới di động)
DECLARE @CId_182 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Thế giới di động');
IF @CId_182 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SOFTWARE DEVELOPER' AND CompanyID = @CId_182)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SOFTWARE DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Phát triển các sản phẩm dựa trên thế mạnh của từng bạn
- Phối hợp với các phòng ban khác để xây dựng giải pháp CNTT theo yêu cầu Dự án như: Mua hàng, Bán hàng, Kho vận, ...
- Nghiên cứu và ứng dụng các công nghệ mới để tối ưu các hệ thống và quy trình nghiệp vụ đang có.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Làm việc tại tập đoàn bán lẻ hàng đầu Việt Nam với văn hóa làm việc trẻ trung, sôi nổi, làm hết sức - chơi hết mình
- Cơ hội chinh chiến nhiều dự án mở rộng kinh doanh trong năm mới và thăng tiến sự nghiệp cùng với sự phát triển của tập đoàn
- Nghỉ mát hàng năm: Team Building, Company Trip, Year-End Party,....
- Hoạt động: Quỹ mái ấm TGDĐ, Hiến máu nhân đạo, Sức khỏe cộng đồng, Bảo vệ môi trường,…
- Đặc biệt: chính sách thưởng cuối năm hấp dẫn theo KPI ( số liệu 2019 từ 3 - 9 tháng thu nhập ), RBL, ESOP,...
- Đặc biệt:  Được làm việc trực tiếp với các dự án lớn, hệ thống thương mại điện tử khổng lồ với lượng truy cập hàng đầu Việt Nam
- Được nghiên cứu, đào tạo và làm việc với các công nghệ / hệ thống tiên tiến nhất như: Micro-services, CI/CD, Graph DB,...
- Môi trường làm việc thân thiện hoà đồng, mức thu nhập cạnh tranh, phúc lợi hấp dẫn ​', N'YÊU CẦU ỨNG VIÊN:
- OOP, C#, .NET 4+, ASP.NET MVC 4+, Java
- Webservice, WCF Service, Web API
- HTML, CSS, Javascript
- More skill:
- Experience with .NET Core
- Experience with Unit Test
- Experience with Angular JS/Node JS/React JS
- Experience with common Design Patterns
- Experience with SQL
- Experience with No-SQL: Redis, Mongo DB…
- Experience with Full Text Search Engines: ElasticSearch…
- Experience with Message Queuing Service: RabbitMQ, Kafka…
- Experience in Micro-services Architecture
- Tech Stack Title: In-House', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_182, N'TP. Hồ Chí Minh', 1);
END

-- Job #183: LẬP TRÌNH/TƯ VẤN VIÊN TRIỂN KHAI PHẦN MỀM (Công ty Công nghệ Anh Quân)
DECLARE @CId_183 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Công nghệ Anh Quân');
IF @CId_183 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'LẬP TRÌNH/TƯ VẤN VIÊN TRIỂN KHAI PHẦN MỀM' AND CompanyID = @CId_183)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'LẬP TRÌNH/TƯ VẤN VIÊN TRIỂN KHAI PHẦN MỀM', N'MÔ TẢ CÔNG VIỆC:
- Phát triển hệ thống phần mềm tích hợp trong lĩnh vực giáo dục.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mức lượng từ 10.000.000đ đến 15.000.000đ (tùy theo năng lực và kinh nghiệm)
- Được du lịch 1-2 lần/năm.
- Được tham gia teambuilding 2-3 lần/năm.
- Đánh giá tăng lương, thưởng: 6 tháng/lần.
- Hỗ trợ ăn trưa, gửi xe. Thưởng lương thứ 13.
- Được làm việc trong môi trường năng động, trẻ trung và sáng tạo.
- HỒ SƠ ỨNG TUYỂN GỒM:
- Đơn xin việc (tự soạn, không theo mẫu có sẵn).
- Nêu rõ quá trình học tập, làm việc và kết quả/đóng góp của công việc từng phụ trách.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên đã tốt nghiệp đại học, cao đẳng ngành công nghệ thông tin.
- Ưu tiên ứng viên đã có kinh nghiệm lập trình
- Đã lập trình bằng ngôn ngữ C#, LINQ trên nền .Net Framework, sử dụng Visual Studio, cơ sở dữ liệu MS SQL Server.
- Có sử dụng bộ công cụ DevExpress, EntityFramework (EF), giao tiếp client-server qua Web Service (WCF/JSON/XML).
- Có kiến thức tốt về JavaScript, CSS3 và HTML/HTML5.
- Có kinh nghiệm với React.JS, Angular.JS, jQuery,...
- Có tìm hiểu về nghiệp vụ quản lý đào tạo trong các trường đại học, cao đẳng là một lợi thế.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_183, N'TP. Hồ Chí Minh', 1);
END

-- Job #184: LẬP TRÌNH VIÊN (Trung tâm Tin học ĐH Khoa học Tự nhiên)
DECLARE @CId_184 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Trung tâm Tin học ĐH Khoa học Tự nhiên');
IF @CId_184 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'LẬP TRÌNH VIÊN' AND CompanyID = @CId_184)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'LẬP TRÌNH VIÊN', N'MÔ TẢ CÔNG VIỆC:
- Phân tích, thiết kế và phát triển phần mềm phục vụ các đề án Chuyển đổi số cho các Sở, Ban Ngành.
- Tham gia phát triển, triển khai các ứng dụng Công nghệ thông tin trong Chính phủ điện tử, Chính quyền số cho các tỉnh thành phía nam.
- Tham gia phát triển các dự án: IoT, Blockchain, AI, Machine Learning,…

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thu nhập trung bình: tối thiểu 20 triệu/tháng tuỳ theo năng lực làm việc
- Thưởng: theo công sức đóng góp, theo doanh thu dự án, các dịp lễ, tết.
- Khác: du lịch hè hàng năm, BHXH, BHYT theo quy định pháp luật
- Đơn vị: Ban Dự án - TTTH - Trường Đại học Khoa học Tự nhiên TP.HCM', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp đại học công nghệ thông tin hoặc chuẩn bị tốt nghiệp (thời gian làm việc tập trung trên 80%), chuyên ngành lập trình.
- Công nghệ lập trình: C# .Net Core, .Net Framework, ReactJS, HTML, CSS, Bootstrap (ưu tiên các ứng viên đã làm với C# .Net Core, MongoDB)
- Cơ sở dữ liệu: MongoDB, SQL server (ưu tiên ứng viên đã làm với MongoDB)
- có kiến thức nền tảng, kinh nghiệm đã thực tập, sẽ được đào tạo nâng cao.
- Siêng năng, có khả năng tìm hiểu công nghệ mới, chủ động trong công việc.
- Có đam mê lập trình, tạo ra sản phẩm phần mềm phục vụ người dân, cộng đồng
- Cơ hội:
- Được tham gia làm việc thực tế với các dự án lớn, mang tính cộng đồng.
- Sẽ được đào tạo nâng cao về: IoT, Blockchain, AI, Machine Learning,…', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_184, N'TP. Hồ Chí Minh', 1);
END

-- Job #185: NHÂN VIÊN SALES (Công ty Cổ phần Tin học Lạc Việt)
DECLARE @CId_185 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Tin học Lạc Việt');
IF @CId_185 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN SALES' AND CompanyID = @CId_185)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN SALES', N'MÔ TẢ CÔNG VIỆC:
- Phụ trách kinh doanh các giải pháp công nghệ thông tin (phần cứng, phần mềm hoặc giải pháp tích hợp hệ thống, ...)
- Tìm kiếm khách hàng có nhu cầu đầu tư hạ tầng CNTT trên vùng thị trường/ khách hàng được phân công.
- Tiếp cận và khai thác yêu cầu của khách hàng, kết hợp chặt chẽ với đội ngũ tư vấn xây dựng, trình bày, thuyết phục KH ký kết hợp đồng mua các giải pháp CNTT của công ty.
- Theo sát sự tiến triển về kinh doanh của KH, nhằm đáp ứng mọi yêu cầu trước mắt và lâu dài của KH về đầu tư hạ tầng CNTT.
- Duy trì và phát triển mối quan hệ kinh doanh đối với khách hàng cũ và mới.
- Là đầu mối giải quyết các vấn đề liên quan tới sản phẩm và dịch vụ nếu có của KH khi giao dịch với công ty.
- Phối hợp với các phòng ban chức năng trong công ty nhằm đảm bảo sự hài lòng cao nhất của khách hàng.
- Hoàn thành chỉ tiêu doanh thu, lãi gộp hàng tháng, quý, năm của cá nhân.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mức lương: 7.000.000-12.000.000', N'YÊU CẦU ỨNG VIÊN:
- CĐ/ĐH chuyên ngành CNTT/Điện tử viễn thông (nếu chưa có kinh nghiệm) và các ngành khác (nếu có kinh nghiệm kinh doanh lĩnh vực CNTT).
- Yêu thích công việc kinh doanh/bán hàng trong ngành CNTT;
- Am hiểu sản phẩm và thị trường CNTT.
- Ưu tiên có trên 2 năm kinh nghiệm trong lĩnh vực kinh doanh CNTT mảng tích hợp hệ thống, phần mềm hoặc có sẵn mối quan hệ với các dự án tương tự/khách hàng doanh nghiệp.
- Có khả năng xây dựng và gìn giữ mối quan hệ làm việc mang tính hợp tác với khách hàng và đối tác.
- Kỹ năng bán hàng và thuyết trình tốt.
- Có khả năng thuyết phục và đàm phán với khách hàng. Có chí tiến thủ cao, đam mê kinh doanh, không ngại khó;
- Có khả năng làm việc độc lập và làm việc theo nhóm.
- Giao tiếp tiếng Anh tốt.
- Ưu tiên Nam.
- THÔNG TIN KHÁC:
- Thử việc: 60 ngày.
- Đồng nghiệp: Cởi mở, hòa động, sẵn sàng hỗ trợ đồng nghiệp
- Ngày nghỉ: Thứ 7, Chủ nhật
- Thưởng theo chính sách của công ty theo quý.
- Ngành nghề: Bán hàng/ Kinh doanh, Dịch vụ khách hàng
- Công ty: LacViet Computing Corporation', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_185, N'TP. Hồ Chí Minh', 1);
END

-- Job #186: Kỹ sư Hệ thống & Phát triển Phần mềm (Công ty Cổ phần Công nghệ Liên Phát)
DECLARE @CId_186 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Công nghệ Liên Phát');
IF @CId_186 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Kỹ sư Hệ thống & Phát triển Phần mềm' AND CompanyID = @CId_186)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Kỹ sư Hệ thống & Phát triển Phần mềm', N'MÔ TẢ CÔNG VIỆC:
- Tham gia các hoạt động tư vấn, triển khai và cung cấp dịch vụ cho khách hàng.
- Thực hiện khảo sát, thiết kế, tối ưu hóa và troubleshoot phần cứng máy chủ, thiết bị lưu trữ và các phần mềm dịch vụ trên nền tảng OnPremise và On Cloud.
- Triển khai giải pháp CNTT và dự án tích hợp công nghệ thông tin cho khách hàng.
- Thực hiện hỗ trợ kỹ thuật, vận hành, lập tài liệu hướng dẫn sử dụng, khai thác hệ thống sau triển khai dự án.
- Tham gia nghiên cứu, đề xuất các giải pháp, tính năng, công nghệ mới để tối ưu và nâng cao chất lượng dịch vụ.
- Cập nhật và thi các chứng chỉ công nghệ của các hãng.
- Tiếp nhận yêu cầu phát triển phần mềm từ trưởng nhóm/trưởng phòng và từ đó phân tích yêu cầu, xây dựng kế hoạch triển khai
- Lập trình phát triển các phần mềm, xây dựng các báo cáo đáp ứng đúng yêu cầu kinh doanh.
- Hỗ trợ bộ phận phân tích nghiệp vụ những vấn đề liên quan đến kỹ thuật trong trong phát triển phần mềm.
- Tiếp nhận chuyển giao công nghệ từ đối tác, nhà cung cấp giải pháp.
- Tham gia nghiên cứu, tìm hiểu, cập nhật và đề xuất các vấn đề liên quan đến việc duy trì, xây dựng, phát triển phần mềm, triển khai các phần mềm.
- Báo cáo, cập nhật tình trạng thực hiện các công việc được giao cho quản lý.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Chế độ bảo hiểm xã hội, bảo hiểm y tế, bảo hiểm kết hợp con người, tai nạn qua chương trình LPC Care.
- Chế độ lương thưởng hấp dẫn. Thưởng theo kết quả sản xuất kinh doanh, tháng lương 13.
- Chế độ phúc lợi khác theo quy định của Công ty (Đám cưới, đám tang, thai sản…).
- Chế độ thăm quan nghỉ mát hằng năm.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp đại học chuyên ngành CNTT.
- Có kiến thức mạng của Microsoft hoặc Cisco.
- Kiến thức về ảo hóa hạ tầng CNTT, Cloud Computing.
- Hiểu biết về sản phẩm về các thiết bị IT.
- Có kinh nghiệm làm việc với .NET Web application, NodeJS.
- Sử dụng tốt: HTML, CSS, Javascript, Jquery, Bootstrap, JSON, XML,…
- Hiểu rõ kiến thức về OOP, MVC, Coding conventions trên VB.NET hoặc C#.
- Sử dụng được các cơ sở dữ liệu SQL Server, MySQL, Oracle DB.
- Giao tiếp được tiếng Anh.
- Thành thạo Word, Excel, Powerpoint, Visio.
- Kỹ năng làm việc nhóm và giao tiếp tốt.
- Trung thực, có tinh thần trách nhiệm cao, khả năng chịu áp lực công việc cao.
- Có các chứng chỉ chuyên môn quốc tế và kỹ năng mềm là lợi thế.
- Benefit:
- Được làm trong đơn vị dịch vụ chuyên nghiệp về Công Nghệ Thông Tin.
- Môi trường làm việc thân thiện, năng động, sáng tạo, khuyến khích phát triển cá nhân .
- Được tham gia các khóa đào tạo chuyên môn kỹ thuật của các hãng công nghệ, lấy các chứng chỉ quốc tế.
- Tham gia các đợt team-building do Công ty tổ chức, phát triển kỹ năng mềm, tạo cơ hội giao lưu, học hỏi, gắn kết tập thể lao động.
- Hỗ trợ chi phí đi công tác và làm việc ngoài giờ.
- Đơn xin việc (viết tay hoặc đánh máy)
- Bản tóm tắt CV (có dán ảnh)
- Chứng minh thư nhân dân (công chứng)
- Sổ hộ khẩu gia đình (công chứng)
- Giấy khám sức khỏe
- Bằng cấp liên quan (nếu có)
- Bảng điểm các môn học trong trường
- ảnh 3x4', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_186, N'TP. Hồ Chí Minh', 1);
END

-- Job #187: Thực tập sinh Quản trị Hệ thống & Mạng (Công ty TNHH TM DV Giải pháp Việt (vHost))
DECLARE @CId_187 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TNHH TM DV Giải pháp Việt (vHost)');
IF @CId_187 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh Quản trị Hệ thống & Mạng' AND CompanyID = @CId_187)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh Quản trị Hệ thống & Mạng', N'MÔ TẢ CÔNG VIỆC:
- Tìm hiểu về các giải pháp, công nghệ mới trong môi trường Hosting Provider, đặc biệt là ảo hóa và Cloud Computing.
- Nghiên cứu giải pháp tối ưu hệ thống để đáp ứng được lượng truy cập lớn.
- Thu thập thông tin phản hồi của khách hàng về tất cả các dịch vụ để cải thiện chất lượng dịch vụ.
- Cài đặt, triển khai và so sánh hiệu suất giữa các giải pháp trên môi trường Hosting Provider.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mua tên miền tại công ty với chi phí tốt nhất.
- Sử dụng dịch vụ hosting/VPS/Cloud của công ty miễn phí.
- Luôn được trải nghiệm các công nghệ về hosting mới nhất trên thế giới. Công ty luôn luôn tiên phong trong lĩnh vực này.
- Được tham gia các khoá học triển khai nội bộ trực tiếp tại công ty.
- Được học tất cả những gì bạn đam mê vào bất kì thời gian nào và tại bất kì nơi đâu.
- Birthday party, du lịch và team building định kỳ hàng năm.
- Trong thời gian thực tập nếu làm tốt sẽ được giữ lại làm nhân viên chính thức.', N'YÊU CẦU ỨNG VIÊN:
- Kỹ năng chuyên môn:
- Nam – Đang là sinh viên năm 4 và có điểm trung bình từ 6.5 trở lên, ưu tiên chuyên ngành CNTT.
- Có kiến thức về hệ thống Linux, ưu tiên các sinh viên đã học qua môn LPI 1 và LPI 2
- Có tìm hiểu về quản trị hệ thống Web Server, Email Server, VOIP Server
- Có tìm hiểu về Control Panel cho Linux/Windows (cPanel, DirectAdmin, Plesk…).
- Có khả năng đọc hiểu tài liệu Tiếng Anh, ưu tiên các sinh viên có chứng chỉ TOEIC (> 550).
- Kỹ năng mềm:
- Kỹ năng viết và trình bày tài liệu kỹ thuật rõ ràng, mạch lạc.
- Có khả năng giao tiếp tốt, kiên trì, nhẫn nại, chịu áp lực cao.
- Tư duy có hệ thống và khả năng chủ động tổ chức, sắp xếp công việc.
- Làm việc theo nhóm.
- Có thể làm việc tại công ty 4 ngày/tuần hoặc theo ca.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_187, N'TP. Hồ Chí Minh', 1);
END

-- Job #188: Thực tập sinh phần mềm (Công ty Cổ phần Fujinet Systems)
DECLARE @CId_188 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Cổ phần Fujinet Systems');
IF @CId_188 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập sinh phần mềm' AND CompanyID = @CId_188)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập sinh phần mềm', N'MÔ TẢ CÔNG VIỆC:
- Phải hoàn thành tốt công việc mà cấp trên giao trong suốt thời gian thực tập.
- Phải tuân thủ chính sách bảo mật thông tin (thông tin về dự án, thông tin khách hàng…) của công ty.
- Phải tham gia đầy đủ thời gian đã đăng ký thực tập.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được quyền tham gia vào các hoạt động của Dept / Team mà mình đang thực tập.
- Được đào tạo các kỹ năng, quy trình để hoàn thành công việc.
- Được phép tham gia vào dự án thực tế (cấp trên sẽ xem xét)
- Được hưởng lương dự án (Project Bonus) theo mức độ đóng góp nếu có tham gia dự án mà tạo được doanh số.
- Được ưu đãi về lương khởi điểm trong trường hợp thực tập tốt, đủ thời gian quy định và quay lại công ty làm việc ngay sau khi tốt nghiệp.
- Phụ cấp ăn trưa 30.000 VNĐ/ngày (chỉ được tính khi làm nguyên ngày).
- Chi phí gửi xe 5.000 VNĐ/ngày.', N'YÊU CẦU ỨNG VIÊN:
- Là Sinh viên hệ chính quy năm thứ 3, năm thứ 4 của các trường ĐH chuyên ngành Công nghệ thông tin.
- Có học lực khá trở lên.
- Có hạnh kiểm tốt.
- Có nguyện vọng được thực tập trong môi trường làm việc thực tế.
- Được nhà trường xác nhận cho phép tham gia chương trình thực tập', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_188, N'TP. Hồ Chí Minh', 1);
END

-- Job #189: THỰC TẬP SINH PG/DEVELOPER (Công ty TO SOLUTIONS Viet Nam)
DECLARE @CId_189 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TO SOLUTIONS Viet Nam');
IF @CId_189 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'THỰC TẬP SINH PG/DEVELOPER' AND CompanyID = @CId_189)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'THỰC TẬP SINH PG/DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Phát triển những hệ thống training trên nền tảng web theo yêu cầu của bộ phận đào tạo;
- Phụ trách từ front end đến back end cho từng màn hình, chức năng của hệ thống theo sự phân công của leader bộ phận đào tạo;
- Phụ trách Unit test tất cả những màn hình, chức năng mình đã phát triển trước khi chuyển qua cho bộ phận QC/Tester;
- Báo cáo công việc trực tiếp cho Leader bộ phận đào tạo;

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Hỗ trợ chi phí đi lại, ăn uống trong thời gian thực tập;
- Có thể tham gia làm việc bán thời gian trong thời gian đi học hoặc trở thành nhân viên chính thức sau khi tốt nghiệp;
- Được tham gia các hoạt động xây dựng đội nhóm mỗi quý;
- Môi trường làm việc trẻ, năng động, tích cực;
- Môi trường thực hành tiếng nước ngoài, dễ dàng nâng cao khả năng ngoại ngữ, phát triển kỹ năng mềm cho bản thân.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối Đại Học/Cao Đẳng chuyên ngành CNTT;
- Có kiến thức về lập trình web ASP.net, jQuery, C#, Angular, Android (java), HTML, Database: SQLServer;
- Chịu học hỏi, trách nhiệm, nhiệt tình, chủ động trong công việc;
- Có nguyện vọng gắn bó lâu dài với Công ty.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_189, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #190: THỰC TẬP SINH QC/TESTER (Công ty TO SOLUTIONS Viet Nam)
DECLARE @CId_190 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TO SOLUTIONS Viet Nam');
IF @CId_190 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'THỰC TẬP SINH QC/TESTER' AND CompanyID = @CId_190)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'THỰC TẬP SINH QC/TESTER', N'MÔ TẢ CÔNG VIỆC:
- Nghe giải thích nghiệp vụ hệ thống từ leader của bộ phận đào tạo, dựa trên tài liệu thiết kế để test hệ thống, phát hiện lỗi, đảm bảo hệ thống chạy đúng với yêu cầu của bộ phận đào tạo;
- Báo cáo công việc trực tiếp cho Leader bộ phận đào tạo.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Hỗ trợ chi phí đi lại, ăn uống trong thời gian thực tập;
- Có thể tham gia làm việc bán thời gian trong thời gian đi học hoặc trở thành nhân viên chính thức sau khi tốt nghiệp;
- Được tham gia các hoạt động xây dựng đội nhóm mỗi quý;
- Môi trường làm việc trẻ, năng động, tích cực;
- Môi trường thực hành tiếng nước ngoài, dễ dàng nâng cao khả năng ngoại ngữ, phát triển kỹ năng mềm cho bản thân.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối Đại Học/Cao Đẳng chuyên ngành CNTT;
- Có kiến thức về lập trình web ASP.net, jQuery, C#, Angular, Android (java), HTML, Database: SQLServer;
- Chịu học hỏi, trách nhiệm, nhiệt tình, chủ động trong công việc;
- Có nguyện vọng gắn bó lâu dài với Công ty.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_190, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #191: THỰC TẬP SINH ICT ENGINEER (Công ty TO SOLUTIONS Viet Nam)
DECLARE @CId_191 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TO SOLUTIONS Viet Nam');
IF @CId_191 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'THỰC TẬP SINH ICT ENGINEER' AND CompanyID = @CId_191)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'THỰC TẬP SINH ICT ENGINEER', N'MÔ TẢ CÔNG VIỆC:
- Phụ trách quản lý ICT cho công ty và cho các khách hàng sử dụng dịch vụ ICT của công ty:
- Quản lý, bảo trì thiết bị (Server, Network, PC, …);
- Cài đặt phần mềm, quản lý phần mềm và giải quyết những sự cố liên quan đến phần cứng, phần mềm.
- Triển khai các hệ thống phần mềm của công ty cho khách hàng:
- Khảo sát, lên kế hoạch mua sắm thiết bị sử dụng cho hệ thống;
- Triển khai phần cứng (server, thiết bị…), phần mềm, hạ tầng mạng cho khách hàng.
- Đào tạo, hướng dẫn khách hàng sử dụng hệ thống, hỗ trợ khách hàng trong quá trình sử dụng.
- Đảm nhận công việc thiết kế hệ thống, quản lý dự án (Lên kế hoạch, sắp xếp, điều chỉnh schedule …);
- Tiếp nhận, thảo luận yêu cầu từ khách hàng bên Nhật qua internet meeting hoặc công tác qua Nhật để nghe giải thích trực tiếp từ khách hàng;
- Viết tài liệu thiết kế bằng tiếng Nhật & tiếng Việt, sau đó giải thích, phân chia công việc cho các thành viên trong nhóm;
- Là cầu nối truyền tải những vấn đề của dự án cho khách hàng và những yêu cầu bổ sung của khách hàng cho các thành viên trong nhóm;
- Ngôn ngữ, nền tảng lập trình chính là JavaScript, ASP.NET, VB.NET, C#, SQL Server…

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Hỗ trợ chi phí đi lại, ăn uống trong thời gian thực tập;
- Có thể tham gia làm việc bán thời gian trong thời gian đi học hoặc trở thành nhân viên chính thức sau khi tốt nghiệp;
- Được tham gia các hoạt động xây dựng đội nhóm mỗi quý;
- Môi trường làm việc trẻ, năng động, tích cực;
- Môi trường thực hành tiếng nước ngoài, dễ dàng nâng cao khả năng ngoại ngữ, phát triển kỹ năng mềm cho bản thân.
- JAPANESE BrSE
- Được đi onsite dài hạn tại Nhật sau khi vào công ty;
- Nhiều cơ hội học hỏi và thăng tiến trong nghề nghiệp;
- Được hỗ trợ toàn bộ nhà ở khi sang Nhật.;
- Được trợ cấp đi lại.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối Đại Học/Cao Đẳng chuyên ngành CNTT;
- Có kiến thức về Network, phần cứng, phần mềm, hệ thống Windows, office software, cài đặt software;
- Chịu học hỏi, trách nhiệm, nhiệt tình, chủ động trong công việc;
- Có nguyện vọng gắn bó lâu dài với Công ty;
- Nam, tuổi từ 26 đến 33;
- Có kinh nghiệm trên 1 năm với vị trí kỹ sư hệ thống, kinh nghiệm quản lý dự án;
- Có thể làm việc onsite tại Nhật Bản;
- Có kinh nghiệm trong việc viết tài liệu thiết kế hệ thống;
- Tiếng Nhật N2 trở lên hoặc N3 nhưng ở Nhật trong thời gian dài hoặc có kinh nghiệm nhiều ở vị trí BSE.;
- Năng động, hòa đồng, sẵn sàng giúp đỡ các thành viên trong nhóm để dự án hoàn thành đúng kế hoạch.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_191, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #192: LẬP TRÌNH VIÊN (Công ty BITTO Solution)
DECLARE @CId_192 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty BITTO Solution');
IF @CId_192 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'LẬP TRÌNH VIÊN' AND CompanyID = @CId_192)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'LẬP TRÌNH VIÊN', N'MÔ TẢ CÔNG VIỆC:
- Tham gia làm việc tại các dự án phần mềm cho các quốc gia Úc, Nhật, Việt Nam.
- Thực hiện các công việc được giao của trưởng nhóm.
- Sửa chữa, khắc phục các lỗi lập trình.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Có cơ hội onsite ở văn phòng tại Nhật, Úc.
- Cơ hội làm việc trong các dự án quốc tế lớn với các chuyên gia hàng đầu trong lĩnh vực công nghệ thông tin.
- Mức hấp dẫn cạnh tranh với thị trường.
- Thưởng tháng lương thứ 13.
- Được hưởng BHXH, BHYT, BHTN theo chế độ nhà nước ban hành.
- Được hưởng 15 ngày phép mỗi năm
- Giờ làm việc: Từ 8h00 đến 17h00
- Ngày làm việc: Từ thứ 2 đến thứ 6​', N'YÊU CẦU ỨNG VIÊN:
- Yêu cầu bắt buộc:
- Có kinh nghiệm về một trong số các ngôn ngữ lập trình: React Js, Vue Js, Node Js, Java/Java Script, React native, PHP, Python, .Net.
- Có tính kỷ luật cao và trách nhiệm trong công việc.
- Có khả năng làm việc nhóm và giao tiếp tốt.
- Ưu tiên:
- Nắm bắt nhanh xu hướng công nghệ mới.
- Có khả năng giao tiếp thành thạo Tiếng Anh hoặc Tiếng Nhật.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_192, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #193: JAVA/.NET DEVELOPERS (INTERN/ FRESHER) (Công ty FUJINET SYSTEMS)
DECLARE @CId_193 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FUJINET SYSTEMS');
IF @CId_193 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'JAVA/.NET DEVELOPERS (INTERN/ FRESHER)' AND CompanyID = @CId_193)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'JAVA/.NET DEVELOPERS (INTERN/ FRESHER)', N'MÔ TẢ CÔNG VIỆC:
- Tham gia vào các dự án phát triển phần mềm outsource cho khách hàng (Nhật Bản)
- Tham gia lập trình, kiểm thử sản phẩm theo từng dự án của khách hàng (Nhật Bản)
- Sẽ được đào tạo thêm trong quá trình thử việc', N'YÊU CẦU ỨNG VIÊN:
- Lập trình với Java Web như: Java Core, JSP Servlet, Struts, Spring MVC, Spring Boot, ...
- Lập trình với .NET (Web) như: ASP.NET, MVC, Entity Framework, LINQ, ...
- Lập trình với .NET (Winform) như: C# .NET, VB.NET, ...
- Đã làm việc với:  HTML, CSS, Javascript, JQuery, Bootstrap,...
- Đã từng làm với ít nhất một Database: SQL Server, MySQL, Oracle...
- Đọc hiểu nhanh tài liệu tiếng Anh chuyên ngành.
- Nhanh nhẹn, ham học hỏi, tinh thần trách nhiệm cao, trung thực, cẩn thận.
- Ứng viên có kiến thức sau là một lợi thế:', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_193, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #194: KỸ SƯ TRIỂN KHAI KỸ THUẬT (Công ty OpenWay)
DECLARE @CId_194 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty OpenWay');
IF @CId_194 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'KỸ SƯ TRIỂN KHAI KỸ THUẬT' AND CompanyID = @CId_194)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'KỸ SƯ TRIỂN KHAI KỸ THUẬT', N'MÔ TẢ CÔNG VIỆC:
- Có cơ hội tham gia triển khai các dự án tại các ngân hàng hàng đầu Việt Nam.
- Được đào tạo công nghệ, nghiệp vụ liên quan đến lĩnh vực Payment.
- Phối hợp các thành viên khác trong nhóm triển khai thành công giải pháp tới khách hàng.
- Tham gia thiết kế cơ sở dữ liệu, phát triển các ứng dụng, kiểm thử cho hệ thống.
- Xử lý khi có sự cố xảy ra, tối ưu hiệu năng của hệ thống.
- Báo cáo các vấn đề kỹ thuật cho các bên liên quan nếu phát sinh lỗi và kiểm soát khắc phục.
- Tiếp nhận, hỗ trợ, tư vấn, xử lý kỹ thuật cho khách hàng trong quá trình sử dụng.
- Khả năng viết các tài liệu kỹ thuật hoặc cung cấp thông tin đầu vào.
- Có cơ hội được nghiên cứu cải tiến công nghệ mới và đào tạo, để giới thiệu tới khách hàng.
- Có cơ hội được tham ra triển khai các dự án của công ty ở nước ngoài.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mức lương hấp dẫn lên tới $1500, căn cứ theo năng lực làm việc của nhân viên.
- Thưởng khuyến khích, thưởng cuối năm theo kết quả công việc
- Gói bảo hiểm sức khỏe cho cả gia đình (vợ/chồng và con cái) với hạn mức bồi thường lên tới 1 tỷ/người/năm
- Hỗ trợ khám sức khỏe định kỳ: $250/năm
- Công tác phí: trong nước $40/ngày hoặc nước ngoài $75/ngày
- Được tham ra các khóa đào tạo định kỳ hàng năm của công ty dành cho nhân viên.
- Được cung cấp máy tính xách tay
- Nghỉ phép 14 ngày/ năm, nghỉ lễ theo quy định của pháp luật Việt Nam
- Được tham dự các hoạt động hè và team building của công ty diễn ra trong nước và quốc tế.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp đại học ngành công nghệ thông tin hoặc các ngành có liên quan.
- Thành thạo HTML, CSS, Boostrap và ngôn ngữ lập trình Java, JavaScript và PL/SQL.
- Hiểu biết về Oracle là một lợi thế.
- Khả năng làm việc nhóm và làm việc độc lập
- Kỹ năng giao tiếp và đọc hiểu tiếng Anh
- Sáng tạo và ham học hỏi
- Kinh nghiệm làm việc trong môi trường quốc tế là một lợi thế.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_194, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #195: Thực Tập Lập Trình (Java, .NET, Mobile, ABAP…) (Công ty FPT IS)
DECLARE @CId_195 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_195 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực Tập Lập Trình (Java, .NET, Mobile, ABAP…)' AND CompanyID = @CId_195)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực Tập Lập Trình (Java, .NET, Mobile, ABAP…)', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phát triển các ứng dụng trên các nền tảng
- Tham gia phân tích nghiệp vụ, yêu cầu từ khách hàng
- Kiểm tra, fix bug sản phẩm
- Nguyên cứu các công nghệ, giải pháp mới
- Chi tiết sẽ được trao đổi trong buổi phỏng vấn
- Trực lễ tân tiền sảnh Công ty, đón tiếp khách, trực điện thoại tổng đài của công ty
- Quản lý các hồ sơ, giấy tờ, công văn đến, công văn đi
- Hỗ trợ quản lý phòng họp, đội tạp vụ, thẻ xe đăng ký với tòa nhà;
- Hỗ trợ thanh toán, tổng hợp các chi phí hành chính;
- Thực hiện các công việc khác theo phân công của Chánh văn phòng.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được đào tạo lập trình chuyên sâu về các công nghệ
- Được học hỏi, đào tạo và tham gia vào các dự án phần mềm lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng…
- Được đào tạo, hướng dẫn bởi các chuyên gia hàng đầu của FPT Information System
- Được hỗ trợ lương tùy theo năng lực trong quá trình đào tạo
- Được tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.
- Được xem xét tuyển chính thức sau giai đoạn đào tạo
- Học việc Lễ Tân hành chính
- Mức hỗ trợ 5,000,000đ/tháng;
- Trở thành nhân viên chính thức của công ty sau kỳ học việc;
- Tham gia đào tạo và được đào tạo nghiệp vụ nâng cao;
- Được làm việc trong môi trường hiện đại và năng động;
- Được tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc sắp tốt nghiệp chuyên ngành Công nghệ Thông tin hoặc có liên quan
- Có kiến thức lập trình một trong các ngôn ngữ lập trình như: Java, .NET, C#, ASP.NET, React Native, Python…
- Sẵn sàng học hỏi và có khả năng học hỏi nhanh các công nghệ, ngôn ngữ lập trình mới.
- Ưu tiên có thể thực tập fulltime
- Sinh viên năm 4, hoặc mới tốt nghiệp các trường Cao đẳng, Đại học, không yêu cầu kinh nghiệm;
- Nữ, ngoài hình ưa nhìn, giao tiếp tốt, linh hoạt trong công việc;
- Tiếng Anh giao tiếp cơ bản;
- Có khả năng sử dụng Word, Excel;
- Có thể làm việc fulltime từ thứ 2 – thứ 6 hàng tuần.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_195, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #196: Nhân viên Hành chính Lễ tân (Công ty FPT IS)
DECLARE @CId_196 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_196 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên Hành chính Lễ tân' AND CompanyID = @CId_196)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên Hành chính Lễ tân', N'MÔ TẢ CÔNG VIỆC:
- Trực lễ tân tiền sảnh Công ty, đón tiếp khách, trực điện thoại tổng đài của công ty
- Quản lý các hồ sơ, giấy tờ, công văn đến, công văn đi
- Hỗ trợ quản lý phòng họp, đội tạp vụ, thẻ xe đăng ký với tòa nhà;
- Hỗ trợ thanh toán, tổng hợp các chi phí hành chính;
- Thực hiện các công việc khác theo phân công của Chánh văn phòng.
- Hỗ trợ phòng công tác làm thủ tục cho nhân viên mới;
- Làm việc với các phòng ban để theo dõi tình hình nhân sự của từng bộ phận;
- Lưu trữ, sắp xếp hồ sơ nhân sự;
- Hỗ trợ các công việc khác liên quan đến nhân sự;
- Các công việc khác theo sự phân công của quản lý trực tiếp.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Được đào tạo nâng cao kỹ năng chuyên môn
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.
- Thực tập nhân sự
- Được trải nghiệm thực tế, rèn luyện và phát triển bản thân trong một môi trường làm việc năng động, nhiệt huyết;
- Được tham gia các lớp đào tạo chuyên nghiệp trong nhiều lĩnh vực khác nhau của FPT;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.
- Được hỗ trợ, hướng dẫn thực hiện các báo cáo liên quan
- Được ưu tiên xem xét tuyển dụng chính thức sau thời gian thực tập', N'YÊU CẦU ỨNG VIÊN:
- Sắp tốt nghiệp hoặc mới tốt nghiệp các trường Cao đẳng, Đại học các chuyên ngành;
- Không yêu cầu kinh nghiệm;
- Nữ, ngoài hình ưa nhìn, giao tiếp tốt, linh hoạt trong công việc;
- Tiếng Anh giao tiếp cơ bản;
- Có khả năng sử dụng Word, Excel;
- Sinh viên sắp tốt nghiệp hoặc đã tốt nghiệp các chuyên ngành Quản trị nguồn nhân lực, QTKD, ngoại ngữ…
- Đam mê và định hướng phát triển theo lĩnh vực nhân sự
- Kỹ năng giao tiếp tốt
- Nhanh nhẹn, năng động
- Có thể làm việc được fulltime', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_196, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #197: Thực tập Sales Admin (Công ty FPT IS)
DECLARE @CId_197 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_197 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực tập Sales Admin' AND CompanyID = @CId_197)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực tập Sales Admin', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ thực hiện các công việc được giao từ Phòng Kinh doanh: hỗ trợ soạn thảo hợp đồng, báo giá, proposal, hồ sơ thầu,..
- Hỗ trợ telesales và hỗ trợ tổ chức event tại Phòng Kinh doanh
- Chi tiết sẽ trao đổi trao buổi phỏng vấn

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Được hỗ trợ chi phí thực tập hấp dẫn
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Được xem xét tuyển chính thức sau thời gian đào tạo
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc sắp tốt nghiệp các chuyên ngành: Hành chính, QTKD, Tiếng Anh, …
- Có thể làm việc fulltime, không còn vướng bận việc học
- Trung thực, nhanh nhẹn và nhiệt tình với công việc', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_197, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #198: Thực Tập Sinh Event (Công ty FPT IS)
DECLARE @CId_198 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_198 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Thực Tập Sinh Event' AND CompanyID = @CId_198)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Thực Tập Sinh Event', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ triển khai các hoạt động event của FIS
- Cập nhập các dữ liệu liên quan đến công việc theo yêu cầu
- Thực hiện các công việc khác theo yêu cầu của trưởng bộ phận
- Hỗ trợ, tìm kiếm giới thiệu tới khách hàng các giải pháp và dịch vụ của Công ty
- Hỗ trợ các hồ sơ thủ tục cho các hoạt động đấu thầu, quản trị dự án
- Hỗ trợ theo dõi các thủ tục ký kết hợp đồng dịch vụ.
- Thực hiện các công việc khác theo sự phân công của Cán bộ quản lý trực tiếp

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được xem xét tuyển dụng chính thức sau thực tập nếu có đóng góp tốt trong công việc
- Môi trường làm việc năng động, nhiệt tình.
- Được công ty tạo điều kiện làm việc với môi trường thực tế, làm việc đúng chuyên ngành.
- Được tham gia đầy đủ các hoạt động văn hóa phong phú của FPT
- Được hướng dẫn tận tình như hỗ trợ đầy đủ công cụ, tài liệu cần thiết trong quá trình làm việc và làm báo cáo tốt nghiệp (nếu có)
- Thực tập Kinh doanh
- Được trải nghiệm thực tế, rèn luyện và phát triển bản thân trong một môi trường làm việc năng động, nhiệt huyết;
- Được tham gia các lớp đào tạo chuyên nghiệp trong nhiều lĩnh vực khác nhau của FPT;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.
- Được hỗ trợ, hướng dẫn thực hiện các báo cáo liên quan
- Được ưu tiên xem xét tuyển dụng chính thức sau thời gian thực tập', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc sắp tốt nghiệp chuyên ngành: Marketing, QTKD hoặc các ngành tương đương
- Nhanh nhạy, cẩn thận, học hỏi nhanh, giao tiếp tốt.
- Có khả năng sử dụng tin học văn phòng.
- Yêu thích và có định hướng phát triển lâu dài trong lĩnh vực Tổ chức sự kiện.
- Sinh viên năm 3, 4 hoặc đã tốt nghiệp chuyên ngành: Quản Trị Kinh Doanh, Thương Mại, Xuất Nhập Khẩu, Ngoại ngữ,…
- Ưu tiên sử dụng được tiếng Anh
- Yêu thích và có định hướng phát triển trong lĩnh vực Kinh doanh B2B
- Có thể thực tập được fulltime ít nhất 3 tháng', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_198, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #199: Business Analyst (Công ty FPT IS)
DECLARE @CId_199 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_199 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Business Analyst' AND CompanyID = @CId_199)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Business Analyst', N'MÔ TẢ CÔNG VIỆC:
- Tham gia các dự án phần mềm, tiếp nhận, phân tích và chủ động tư vấn các yêu cầu về nghiệp vụ lĩnh vực liên quan Quy trình quản lý dự án.
- Lập và chuẩn bị các tài liệu, hồ sơ cho yêu cầu phát triển và chuyển cho bộ phận lập trình thực hiện.
- Tìm hiểu, nắm bắt các quy trình, quy định nghiệp vụ phải tuân thủ.
- Kiểm soát việc đáp ứng yêu cầu nghiệp vụ của các bộ phận khác khi phát triển ứng dụng, đào tạo cho các thành viên dự án và những bên liên quan đều hiểu nghiệp vụ
- Tham gia phối hợp với tester kiểm tra kết quả phát triển, đảm bảo phù hợp với nội dung yêu cầu đã thống nhất.
- Soạn thảo và ban hành tài liệu hướng dẫn sử dụng sản phẩm công nghệ cho người dùng cuối.
- Thực hiện các công việc khác theo sự phân công của Quản lý trực tiếp

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu;
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau;
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng,..;
- Môi trường làm việc thân thiện, năng động;
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm;
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Du lịch/nghỉ mát cùng công ty hàng năm;
- 12 ngày phép, 03 ngày nghỉ mát trong năm và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng cuối năm;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.
- ​', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Đại học chuyên ngành CNTT hoặc có liên quan
- Có ít nhất 01 năm kinh nghiệm trở lên ở vị trí tương đương
- Hiểu biết về quy trình nghiệp vụ, sản phẩm, dịch vụ, ứng dụng công nghệ là một lợi thế
- Nắm vững các kỹ năng thu thập, phân tích nghiệp vụ
- Khả năng phân tích, xử lý vấn đề, diễn đạt vấn đề từ tổng quát đến cụ thể chi tiết mạch lạc, rõ ràng.
- Tư duy logic tốt, nhanh nhạy, tinh thần trách nhiệm cao với công việc, thái độ làm việc tích cực.
- Tiếng Anh tốt là một lợi thế', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_199, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #200: Machine Learning Engineer (Công ty FPT IS)
DECLARE @CId_200 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_200 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Machine Learning Engineer' AND CompanyID = @CId_200)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Machine Learning Engineer', N'MÔ TẢ CÔNG VIỆC:
- Sử dụng các công cụ (Python, Scala, Tensorflow, Py/Spark) để xây dựng feature store và phát triển các mô hình Machine Learning quy mô lớn.
- Áp dụng deep learning vào dữ liệu văn bản, mạng và chuỗi thời gian.
- Có khả năng phát triển từ đàu đến cuối từ môi trường Development đến mồi trường Production
- Làm việc với khách hàng trong việc xác định các yêu cầu có thể được giải quyết bằng các kỹ thuật khoa học dữ liệu, tư vấn và cung cấp dịch vụ cho khách hàng.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: từ thứ Hai tới thứ Sáu;
- Cơ hội làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau;
- Cơ hội học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..;
- Môi trường làm việc thân thiện, năng động;
- Tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Khám sức khỏe định kỳ;
- Du lịch/nghỉ mát cùng công ty hàng năm;
- 12 ngày phỉ phép, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.
- ​', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành Công nghệ thông tin, Khoa học kỹ thuật hoặc có liên quan;
- Có ít nhất 3 năm kinh nghiệm thực hành với Machine Learning, viết mã bằng Python / PySpark, điện toán phân tán
- Ham học hỏi, nghiên cứu và tạo ra ý tưởng, thoải mái với dữ liệu quy mô lớn
- Hiểu toàn cảnh Machine Learning hiện đại và các cơ sở toán học của nó
- Khả năng bàn giao các sản phẩm, định hướng kết quả, nhanh nhẹn,
- Kỹ năng giao tiếp (viết, nói), thuyết trình tốt.
- Sử dụng tiếng anh giao tiếp là một lợi thế', N'20 - 35 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_200, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #201: Security Engineer (Công ty FPT IS)
DECLARE @CId_201 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_201 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Security Engineer' AND CompanyID = @CId_201)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Security Engineer', N'MÔ TẢ CÔNG VIỆC:
- Nghiên cứu, thiết kế, triển khai tích hợp các giải pháp về bảo mật như:Firewall, IPS, IDS, Endpoint Security, Ảo hóa & điện toán đám mây (Cloud Security)
- Nghiên cứu, thiết kế, triển khai tích hợp các giải pháp về mạng gồm: Hệ thống mạng LAN/WAN/Campus, Data Center, Monitoring system
- Triển khai và xử lý các sự cố liên quan đến bảo mật.
- Làm việc với Hãng/ nhà cung cấp để tư vấn và triển khai các giải pháp bảo mật.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: từ thứ Hai tới thứ Sáu;
- Cơ hội làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau;
- Cơ hội học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..;
- Môi trường làm việc thân thiện, năng động;
- Tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Khám sức khỏe định kỳ;
- Du lịch/nghỉ mát cùng công ty hàng năm;
- 12 ngày phỉ phép, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc tốt nghiệp các trường Đại học – chuyên ngành ngành Công nghệ thông tin, An toàn thông tin, Điện tử viễn thông.
- Có kiến thức về Mạng máy tính.
- Có kiến thức về An ninh mạng.
- Có kiến thức về các sản phẩm và công nghệ:  Firewall, IPS, IDS, Endpoint Security.
- Có khả năng trình bày và truyền đạt tốt.
- Khả năng nghe nói, đọc hiểu và viết tài liệu tiếng Anh tốt là lợi thế
- Ưu tiên các ứng viên có các chứng chỉ công nghệ CCNA, CCNP, MCSE hoặc chứng chỉ bảo mật.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_201, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #202: Sales Executive (B2B) (Công ty FPT IS)
DECLARE @CId_202 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_202 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Sales Executive (B2B)' AND CompanyID = @CId_202)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Sales Executive (B2B)', N'MÔ TẢ CÔNG VIỆC:
- Tiềm kiếm, phát triển và giới thiệu tới khách hàng các giải pháp, phần mềm và dịch vụ CNTT
- Nghiên cứu thị trường, thu thập và xây dựng database khách hàng tiềm năng
- Đàm phán, thương lượng và thuyết phục khách hàng sử dụng dịch vụ
- Phối hợp với các bộ phận phòng ban có liên quan để triển khai dịch vụ và chăm sóc Khách hàng
- Đề xuất và thực hiện các kế hoạch, chiến lược kinh doanh để quảng bá thương hiệu công ty
- Công việc sẽ trao đổi chi tiết thêm trong quá trình phỏng vấn.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Được khám sức khỏe định kỳ;
- Du lịch/nghỉ mát cùng công ty hàng năm.
- 12 ngày nghỉ phép, 03 ngày nghỉ mát/năm và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp ĐH chuyên ngành Kinh tế, Quản trị Kinh doanh, Ngoại ngữ, Công nghệ Thông tin…
- Đam mê kinh doanh, chủ động trong công việc.
- Ưu tiên có hiểu biết, kiến thức về Công nghệ thông tin
- Kỹ năng trình bày/thuyết trình tốt, kỹ năng đàm phán, thuyết phục khách hàng tốt;', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_202, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #203: NV Tư Vấn Phần Mềm (Pre-sales) (Công ty FPT IS)
DECLARE @CId_203 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_203 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NV Tư Vấn Phần Mềm (Pre-sales)' AND CompanyID = @CId_203)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NV Tư Vấn Phần Mềm (Pre-sales)', N'MÔ TẢ CÔNG VIỆC:
- Khảo sát nhu cầu; phân tích; tư vấn và đưa ra mô hình, giải pháp công nghệ thông tin phù hợp.
- Phối hợp với bộ phận kinh doanh/bộ phận sản xuất giới thiệu và tư vấn sản phẩm, dịch vụ cho khách hàng.
- Lập hồ sơ giải pháp, thiết kế tổng thể, lập dự toán cho dự án.
- Phối hợp với các bộ phận liên quan trong quy trình thầu dự án.
- Nghiên cứu, đề xuất giải pháp mới

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Được khám sức khỏe định kỳ;
- Du lịch/nghỉ mát cùng công ty hàng năm.
- 12 ngày phép/năm, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp ĐH/CĐ chuyên Ngành CNTT hoặc có liên quan
- Có kinh nghiệm ở vị trí tương đương hoặc vị trí BA, Triển khai phần mềm
- Ưu tiên có khả năng nắm bắt nhanh các sản phẩm phầm mềm
- Có kỹ năng giao tiếp tốt, trình bày thuyết phục, giải quyết tình huống,...
- Có kỹ năng viết và trình bày tài liệu kỹ thuật rõ ràng, mạch lạc.
- Có khả năng đi công tác.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_203, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #204: Nhân viên Tư vấn Giải pháp (Phần cứng) (Công ty FPT IS)
DECLARE @CId_204 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_204 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên Tư vấn Giải pháp (Phần cứng)' AND CompanyID = @CId_204)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên Tư vấn Giải pháp (Phần cứng)', N'MÔ TẢ CÔNG VIỆC:
- Tiếp nhận và khảo sát nhu cầu của khách hàng. Phân tích nhu cầu, tư vấn và đưa ra mô hình, giải pháp công nghệ thông tin.
- Chuẩn bị tài liệu trình bày giải pháp cho khách hàng. xây dựng hồ sơ giải pháp, thiết kế tổng thể, lập dự toán, làm hồ sơ thầu
- Tiếp nhận và khảo sát nhu cầu của khách hàng. Phân tích nhu cầu, tư vấn và đưa ra mô hình, giải pháp công nghệ thông tin.
- Hỗ trợ đội kinh doanh tư vấn giải pháp, dịch vụ cho khách hàng.
- Xây dựng giải pháp, thuyết trình, Demo và POC giải pháp, sản phẩm, dịch vụ hạ tầng CNTT

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Thu nhập cạnh tranh 20-30 triệu/tháng thưởng tháng 13, hiệu quả kinh doanh
- Thường xuyên được tham dự các khóa đào tạo, chuyên môn của các công ty Microsoft, VMWare, Cisco, IBM, HP, Dell
- Cơ hội làm việc với các hệ thống thiết bị, LAB với công nghệ mới nhất của các công ty như Microsoft, VMWare, Cisco, IBM, HP, Dell…
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Được khám sức khỏe định kỳ;
- Du lịch/nghỉ mát cùng công ty hàng năm.
- 12 ngày phỉ phép, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức và kinh nghiệm về thiết kế, triển khai các giải pháp CNTT (  Hạ tầng, công nghệ mạng, voice, máy chủ, ảo hóa, bảo mật… )
- Có khả năng giao tiếp, trình bày tốt
- Đọc hiểu tiếng Anh
- Tốt nghiệp đại học chuyên ngành Công nghệ thông tin, Điện tử Viễn thông hoặc có liên quan  là một lợi thế
- Có kinh nghiệm làm việc với các cơ quan nhà nước là một lợi thế', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_204, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #205: Nhân viên Triển khai Phần mềm (Công ty FPT IS)
DECLARE @CId_205 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_205 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên Triển khai Phần mềm' AND CompanyID = @CId_205)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên Triển khai Phần mềm', N'MÔ TẢ CÔNG VIỆC:
- Tư vấn, triển khai, cài đặt hệ thống phần mềm cho các dự án
- Giới thiệu, hướng dẫn và hỗ trợ sử dụng phần mềm sau khi triển khai.
- Kiểm tra phần mềm, đảm bảo chất lượng hệ thống khi triển khai.
- Đào tạo hướng dẫn khách hàng sử dụng phần mềm của công ty.
- Hỗ trợ khách hàng trực tiếp, tận nơi, khi khách hàng có gặp khó khăn trong việc vận hành phần mềm.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Du lịch/nghỉ mát cùng công ty hàng năm.
- 12 ngày phỉ phép, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.
- ​', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc có liên quan
- Kỹ năng giao tiếp tốt, năng động, phân tích đàm phán, giải quyết vấn đề tốt.
- Có khả năng làm việc độc lập và hoàn thành công việc đúng kế hoạch và hiệu quả
- Khả năng làm việc dưới áp lực cao, làm việc theo nhóm và làm việc độc lập
- Ưu tiên có kinh nghiệm triển khai phần mềm
- Ưu tiên có kiến thức cơ bản về cơ sở dữ liệu SQL Server', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_205, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #206: Nhân Viên Kỹ Thuật Máy ATM (Công ty FPT IS)
DECLARE @CId_206 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_206 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân Viên Kỹ Thuật Máy ATM' AND CompanyID = @CId_206)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân Viên Kỹ Thuật Máy ATM', N'MÔ TẢ CÔNG VIỆC:
- Bảo hành, Bảo trì ATM
- Xử lý sự cố lỗi phần cứng (board, card, nguồn ATX, UPS ….)
- Kiểm tra, vận hành, chạy thử, đánh giá mức độ ổn định thiết bị….
- Tiếp nhận và tự nghiên cứu tìm hiểu xử lý các lỗi liên quan đến Phần mềm, hệ thống…
- Các công việc khác trao đổi cụ thể khi phỏng vấn
- Địa điểm làm việc: Đường Phan Xích Long, Phú Nhuận

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Du lịch/nghỉ mát cùng công ty hàng năm.
- 15 ngày phép/năm và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Chuyên Ngành:  Cơ Điện Tử, Điện Tử, Công Nghệ Thông Tin
- Có kinh nghiệm sửa chữa thiết bị cơ điện tử
- Kinh nghiệm về hệ thống Server, Máy Chủ
- Trung thực cầu tiến, có khả năng làm việc nhóm và kỹ năng giao tiếp tốt', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_206, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #207: NV Kiểm thử Phần mềm (Tester) (Công ty FPT IS)
DECLARE @CId_207 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_207 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NV Kiểm thử Phần mềm (Tester)' AND CompanyID = @CId_207)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NV Kiểm thử Phần mềm (Tester)', N'MÔ TẢ CÔNG VIỆC:
- Lập chiến lược test, kế hoạch thực hiện test cho các dự án phần mềm
- Thiết kế testcase cho phần mềm dựa trên tài liệu yêu cầu, tài liệu đặc tả và thiết kế.
- Thực hiện test dựa trên testplan và testcase
- Tìm lỗi sản phẩm, phân tích nguyên nhân gây ra lỗi và quản lý hoạt động fix lỗi.
- Làm báo cáo test và đánh giá chất lượng sản phẩm trước khi bàn giao cho khách hàng.
- Đề xuất các hoạt động cải tiến chất lượng sản phẩm

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Du lịch/nghỉ mát cùng công ty hàng năm.
- 12 ngày phép/năm, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.
- ​', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Đại học chuyên ngành CNTT hoặc tương đương
- Ưu tiên đã có kinh nghiệm từ 01 năm ở vị trí Tester
- Yêu thích công việc nghiên cứu và phát triển sản phẩm
- Có tính cẩn thận, tỉ mỉ, kiên nhẫn, có trách nhiệm và chịu được áp lực công việc trong công việc
- Có khả năng làm việc độc lập và theo nhóm
- Có kỹ năng giao tiếp, kỹ năng giải quyết vấn đề tốt
- Có kiến thức về phát triển dự án theo phương pháp Agile
- Chứng chỉ liên quan đến nghiệp vụ test, ISTQB là điểm cộng', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_207, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #208: Full Stack Developer (Công ty FPT IS)
DECLARE @CId_208 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT IS');
IF @CId_208 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Full Stack Developer' AND CompanyID = @CId_208)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Full Stack Developer', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phát triển và nghiên cứu các giải pháp về các Dự án lớn Smart city, iHotel, Y tế, Bank…
- Xây dựng và chỉnh sửa các module, tính năng theo yêu cầu;
- Được tiếp cận Docker và Kubernetes trong development và deployment.
- Nghiên cứu công nghệ mới, áp dụng cải tiến business framework;
- Được tham gia toàn bộ quy trình phát triển phần mềm;
- Sẽ trao đổi chi tiết thêm khi phỏng vấn;

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Được khám sức khỏe định kỳ;
- Du lịch/nghỉ mát cùng công ty hàng năm.
- 12 ngày phép/năm, 3 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc tương đương;
- Có kinh nghiệm lập trình với  Angular, NodeJS, MongoDB
- Có khả năng tổng hợp, phân tích, thiết kế, lập kế hoạch tốt;
- Có khả năng giao tiếp, đọc & hiểu tài liệu tiếng Anh chuyên ngành kỹ thuật.
- Khả năng làm việc độc lập và teamwork tốt.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_208, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #209: PHP INTERN (Công ty VTI Academy)
DECLARE @CId_209 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VTI Academy');
IF @CId_209 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'PHP INTERN' AND CompanyID = @CId_209)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'PHP INTERN', N'MÔ TẢ CÔNG VIỆC:
- Được tham gia vào các dự án thực tế sau quá trình training.
- Lập trình Backend và FrontEnd cho dự án về quản lý quy trình VTI.
- Thực hiện Integrate Frontend, Backend.
- Đọc hiểu tài liệu kỹ thuật, tìm hiểu và phân tích yêu cầu sản phẩm, thiết kế tính năng, nghiên cứu các công nghệ được phân công.
- Các công việc khác theo yêu cầu.
- Project Description
- Team size 10 người.
- Phát triển web và mobi cho ứng dụng tìm kiếm và tuyển dụng nhân sự.
- Full lifecycle.
- Dự án đang vào giai đoạn vận hành và nâng cấp.', N'YÊU CẦU ỨNG VIÊN:
- Là sinh viên năm cuối các trường đại học, chuyên ngành về công nghệ thông tin phần mềm
- Có hiểu biết cơ bản, nắm chắc principle về software development.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_209, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #210: JAVA/.NET Fresher Developers (Web/ Winform) (CÔNG TY FUJINET SYSTEMS A)
DECLARE @CId_210 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FUJINET SYSTEMS A');
IF @CId_210 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'JAVA/.NET Fresher Developers (Web/ Winform)' AND CompanyID = @CId_210)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'JAVA/.NET Fresher Developers (Web/ Winform)', N'MÔ TẢ CÔNG VIỆC:
- Tham gia vào các dự án phát triển phần mềm outsource cho khách hàng (Nhật Bản)
- Tham gia lập trình, kiểm thử sản phẩm theo từng dự án của khách hàng (Nhật Bản)
- Sẽ được đào tạo thêm trong quá trình thử việc', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối (Full-time/ Part-time) hoặc mới tốt nghiệp các trường Đại học, Cao đẳng các ngành liên quan đến CNTT,…', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_210, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #211: Web developer (CÔNG TY TNHH ALIVE VIỆT NAM THÔNG BẢO)
DECLARE @CId_211 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY TNHH ALIVE VIỆT NAM THÔNG BẢO');
IF @CId_211 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Web developer' AND CompanyID = @CId_211)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Web developer', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phát triển website responsive sử dụng HTML5 / CSS / JavaScript
- Sử dụng WordPress xây dựng hệ thống quản trị nội dung (CMS)
- Thực hiện bảo trì và nâng cấp các website của khách hàng
- Xây dựng và tối ưu hóa website theo chuẩn Google SEO
- Sử dụng các thư viện jQuery, animation', N'YÊU CẦU ỨNG VIÊN:
- Số lượng: 6 người nam/nữ
- Trình độ chuyên môn:', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_211, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #212: JAVA/.NET Fresher Developers (Web/ Winform) (CÔNG TY FUJINET)
DECLARE @CId_212 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FUJINET');
IF @CId_212 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'JAVA/.NET Fresher Developers (Web/ Winform)' AND CompanyID = @CId_212)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'JAVA/.NET Fresher Developers (Web/ Winform)', N'MÔ TẢ CÔNG VIỆC:
- Tham gia vào các dự án phát triển phần mềm outsource cho khách hàng (Nhật Bản)
- Tham gia lập trình, kiểm thử sản phẩm theo từng dự án của khách hàng (Nhật Bản)
- Sẽ được đào tạo thêm trong quá trình thử việc', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối (Full-time/ Part-time) hoặc mới tốt nghiệp các trường Đại học, Cao đẳng các ngành liên quan đến CNTT,…', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_212, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #213: THỰC TẬP SINH IT (BỆNH VIỆN JW HÀN QUỐC)
DECLARE @CId_213 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'BỆNH VIỆN JW HÀN QUỐC');
IF @CId_213 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'THỰC TẬP SINH IT' AND CompanyID = @CId_213)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'THỰC TẬP SINH IT', N'MÔ TẢ CÔNG VIỆC:
- Cài đặt các phần mềm cho hệ thống máy tính phục vụ nhu cầu hoạt động bệnh viện
- Tham gia xây dựng hệ thống thông tin và đảm bảo tính bảo mật.
- Lập kế hoạch bảo trì, bảo dưỡng định kỳ hàng tháng máy vi tính của Bệnh viện.
- Bảo dưỡng định kỳ hệ thống mạng Internet, mạng nội bộ trong hệ thống chẩn đoán hình ảnh, nha khoa, thẩm mỹ
- Đảm bảo phần cứng máy tính như ổ cứng HDD, chuột, bàn phím... hoạt động bình thường.
- Cài đặt máy và các thiết bị ngoại vi cần thiết (như bộ định tuyến, máy in, máy photocopy...).
- Quản lý các sự cố máy tính: cài đặt, xử lý lỗi windows, cài phần mềm, backup data, xử lý các vấn đề về phần cứng máy tính.
- Quản lý, giám sát hệ thống Camera.
- Quản lý các hệ thống thiết bị điện tử tại Bệnh viện: Máy chiếu, máy in, máy photocopy…
- Hỗ trợ các công việc nghiệp vụ khác theo sự phân công.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được trải nghiệm môi trường làm việc thực tế, chuyên nghiệp, thân thiện;
- Được bố trí tham gia trực tiếp vào các phòng ban của Bệnh viện;
- Đặc biệt trong quá trình thực tập nếu làm việc tốt sẽ có cơ hội trở thành nhân viên chính thức tại Bệnh viện.
- Được hưởng các chế độ của Bệnh viện về đào tạo trong thời gian thực tập;
- Được Bệnh viện hỗ trợ chi phí đi lại, ăn trưa và chi phí khác, sinh viên nào làm tốt sẽ có thưởng;
- Được trợ giúp chuyên môn trong thời gian chuẩn bị “Chuyên đề thực tập”;
- THÔNG TIN ỨNG TUYỂN
- Thời gian làm việc: Thứ 2 – Thứ 7 (Giờ hành chính)
- Mức hỗ trợ thực tập: Từ 2 – 4 triệu đồng/tháng', N'YÊU CẦU ỨNG VIÊN:
- Là sinh viên năm cuối đang theo học các ngành Công nghệ thông tin hoặc sinh viên mới ra trường cần môi trường để trau dồi kinh nghiệm.
- Có sức khỏe, yêu thích và đam mê công việc
- Có đạo đức, phẩm chất, ý thức kỷ luật tốt
- Giao tiếp tiếng Anh tốt và Thành thạo tin học văn phòng là một lợi thế', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_213, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #214: FUJINET TUYỂN 20 FRESHER (JAVA/.NET) (CÔNG TY FUJINET)
DECLARE @CId_214 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FUJINET');
IF @CId_214 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'FUJINET TUYỂN 20 FRESHER (JAVA/.NET)' AND CompanyID = @CId_214)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'FUJINET TUYỂN 20 FRESHER (JAVA/.NET)', N'MÔ TẢ CÔNG VIỆC:
- Tham gia vào các dự án phát triển phần mềm outsource cho khách hàng (Nhật Bản)
- Tham gia lập trình, kiểm thử sản phẩm theo từng dự án của khách hàng (Nhật Bản)
- Sẽ được đào tạo thêm trong quá trình thử việc', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối (Full-time/ Part-time) hoặc mới tốt nghiệp các trường Đại học, Cao đẳng các ngành liên quan đến CNTT,…', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_214, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #215: KỸ SƯ IOT (NHÂN VIÊN TRIỂN KHAI GIẢI PHÁP) (CÔNG TY CP QUỐC TẾ ECOZEN)
DECLARE @CId_215 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY CP QUỐC TẾ ECOZEN');
IF @CId_215 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'KỸ SƯ IOT (NHÂN VIÊN TRIỂN KHAI GIẢI PHÁP)' AND CompanyID = @CId_215)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'KỸ SƯ IOT (NHÂN VIÊN TRIỂN KHAI GIẢI PHÁP)', N'MÔ TẢ CÔNG VIỆC:
- Thực hiện khảo sát nhà máy và lên phương án đề xuất kỹ thuật về giải pháp IoT cho khách hàng: Nguồn từ bộ phận bán hàng, bộ phận IoT, Marketing,…
- Thực hiện triển khai giải pháp IoT tại hiện trường: Thực hiện công việc online, offline tại hiện trường theo thực tế triển khai giải pháp
- Nghiên cứu và phát triển giải pháp mới, cải tiến giải pháp hiện hữu, bảo mật thông tin giải pháp
- Dịch vụ hỗ trợ kỹ thuật sau triển khai giải pháp IoT: Xử lý online/offline khi có yêu cầu phát sinh sau triển khai 24/7
- Thực hiện các công việc khác và hỗ trợ các phòng ban liên quan: Đào tạo nhân viên bán hàng, hỗ trợ marketing giải pháp, tham gia và tổ chức hội thảo giải pháp,…

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thu nhập: 8,000,000 – 11,000,000 VND
- Được cấp laptop cùng các công cụ hỗ trợ công việc
- Thưởng tháng 13, thưởng các ngày lễ tết, thưởng theo HQKD, thưởng đột xuất
- Tham gia đầy đủ các loại BHXH theo quy định, Bảo hiểm sức khỏe và các loại phụ cấp như: điện thoại, công tác phí...
- Các chế độ phúc lợi khác: khám sức khỏe định kỳ, du lịch hàng năm, các chương trình tạo động lực & gắn kết
- Cơ hội thăng tiến, phát triển nghề nghiệp, tham gia các khóa đào tạo theo nhu cầu công việc
- Môi trường làm việc mở và liên kết giữa các thành viên, tôn trọng sự khác biệt của mỗi thành viên, trẻ trung và năng động', N'YÊU CẦU ỨNG VIÊN:
- Nam, độ tuổi từ 22-35 tuổi
- Tốt nghiệp: Cao đẳng, Đại học chuyên ngành Công nghệ thông tin (phần mềm, mạng máy tính), kinh nghiệm về các loại CSDL như SQLServer, PosgreSQL, Oracle,…
- Có khả năng đọc hiểu tài liệu Tiếng Anh
- Kỹ năng: Giao tiếp, lập kế hoạch, báo cáo và xử lý tình huống
- Thái độ: Trung thực, chăm chỉ, cẩn thận, chịu được áp lực công việc, có trách nhiệm với công việc được giao', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_215, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #216: NHÂN VIÊN SALES IOT (CÔNG TY CP QUỐC TẾ ECOZEN)
DECLARE @CId_216 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY CP QUỐC TẾ ECOZEN');
IF @CId_216 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN SALES IOT' AND CompanyID = @CId_216)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN SALES IOT', N'MÔ TẢ CÔNG VIỆC:
- Đảm bảo doanh số bán hàng theo chỉ tiêu được giao:
- + Lập kế hoạch bán hàng, kế hoạch công tác tuần/tháng/quý
- + Tìm kiếm và phát triển danh sách KH
- + Trực tiếp giao dịch với KH để giới thiệu và bán sản phẩm/dịch vụ của Công ty
- + Liên hệ với KH qua các kênh bằng nhiều hình thức: gọi điện thoại, tin nhắn, email, trực tiếp,...
- + Tiếp nhận, xử lý đơn hàng của KH đến khi hoàn tất giao hàng
- Tiếp cận KH và giới thiệu sản phẩm:
- + Hiểu rõ về thông tin về sản phẩm, dịch vụ công ty đang kinh doanh và quy trình làm việc
- + Tìm hiểu về sản phẩm của đối thủ cạnh tranh và các sản phẩm tương tự
- Tiếp nhận và xử lý đơn hàng của KH đến khi hoàn tất giao hàng
- Theo dõi xử lý khiếu nại của KH và lập báo cáo bán hàng theo tuần/tháng/quý/năm
- Quản lý dữ liệu khách hàng và thực hiện các chương trình chăm sóc khách hàng:
- + Thường xuyên cập nhật dữ liệu khách hàng vào hệ thống
- + Định kỳ lên các chương trình chăm sóc khách hàng, phối hợp triển khai thực hiện và thu nhập những thông tin phản hồi (làm hội thảo, làm dịch vụ kỹ thuật, tiếp cận KH,…)

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thu nhập: 9,000,000 – 13,000,000 VND + thưởng doanh số
- Được cấp laptop cùng các công cụ hỗ trợ công việc
- Thưởng tháng 13, thưởng các ngày lễ tết, thưởng theo HQKD, thưởng đột xuất
- Tham gia đầy đủ các loại BHXH theo quy định, Bảo hiểm sức khỏe và các loại phụ cấp như: điện thoại, công tác phí...
- Các chế độ phúc lợi khác: khám sức khỏe định kỳ, du lịch hàng năm, các chương trình tạo động lực & gắn kết
- Cơ hội thăng tiến, phát triển nghề nghiệp, tham gia các khóa đào tạo theo nhu cầu công việc
- Môi trường làm việc mở và liên kết giữa các thành viên, tôn trọng sự khác biệt của mỗi thành viên, trẻ trung và năng động
- ĐĂNG KÝ ỨNG TUYỂN
- Liên hệ trực tiếp: tại văn phòng Ecozen các khu vực cả nước
- Bạn có thể tìm hiểu thêm thông tin về Công ty tại websites: https://eco-zenergy.com/ và văn hóa Công ty tại Fanpage tuyển dụng: https://www.facebook.com/tuyendungecozen
- Đính kèm:
- LogoHPT.png', N'YÊU CẦU ỨNG VIÊN:
- Nam, độ tuổi từ 22-35 tuổi
- Tốt nghiệp: Cao đẳng, Đại học chuyên ngành Công nghệ thông tin, Kinh tế, Quản trị Kinh doanh
- Ít nhất 01 năm kinh nghiệm ở vị trí tương đương
- Hiểu biết về kinh doanh, marketing, telesales, chăm sóc khách hàng, xây dựng mạng lưới khách hàng
- Có khả năng đọc hiểu tài liệu Tiếng Anh
- Kỹ năng: Giao tiếp, đàm phán, thuyết phục
- Thái độ: Trung thực, chăm chỉ, ham học hỏi, tinh thần trách nhiệm cao', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_216, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #217: BUSINESS ANALYST (Công ty cổ phần dịch vụ công nghệ tin học HPT)
DECLARE @CId_217 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty cổ phần dịch vụ công nghệ tin học HPT');
IF @CId_217 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'BUSINESS ANALYST' AND CompanyID = @CId_217)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'BUSINESS ANALYST', N'MÔ TẢ CÔNG VIỆC:
- ⇒Khảo sát, thu thập, phân tích cơ cấu tổ chức, yêu cầu nghiệp vụ, các quy tắc nghiệp vụ của tổ chức.
- ⇒Tư vấn, thiết kế quy trình tương lai.
- ⇒Xây dựng tài liệu phân tích yêu cầu nghiệp vụ hoặc đặc tả yêu cầu người dùng. Quản lý hệ thống tài liệu.
- ⇒Hỗ trợ xây dựng kịch bản kiểm thử và kiểm thử theo nghiệp vụ hoặc người dùng cuối. Hỗ trợ nhóm kiểm thử để
- bảo đảm chất lượng sản phẩm.
- ⇒Xây dựng tài liệu hướng dẫn sử dụng cho người dùng cuối và hỗ trợ tổ chức đào tạo nghiệp vụ cho các bên liên
- quan có nhu cầu.
- ⇒Hỗ trợ phân tích, xử lý các lỗi nghiệp vụ phát sinh trên phần mềm trong quá trình vận hành và phối hợp với nhà
- cung cấp sửa các lỗi phát sinh liên quan đến nghiệp vụ trong trường hợp do lỗi của hệ thống, không tự khắc phục
- được.
- ⇒Phối hợp xây dựng tài liệu kỹ thuật, tư vấn, trình bày và demo giải pháp cho khách hàng.', N'YÊU CẦU ỨNG VIÊN:
- ⇒Có kiến thức về quy trình phát triển phần mềm, đặc biệt là phân tích yêu cầu phần mềm trong Waterfall / Agile / Scrum.
- ⇒Có khả năng tìm kiếm, thu thập và tổng hợp thông tin nhanh chóng, đáng tin cậy.
- ⇒Có kỹ năng viết tài liệu (như BRD, URD, SRS,…)
- ⇒Có kỹ năng thiết kế giao diện ứng dụng (như Balsamiq,…).
- ⇒Có kỹ năng phân tích thiết kế hệ thống, mô hình hóa dữ liệu và quy trình bằng BPMN, Petrinet hoặc EPC (như Visio,…) và hiểu biết về Data Flow.
- ⇒Có kỹ năng đào tạo và thuyết trình.
- ⇒Có kỹ năng giao tiếp với khách hàng, đối tác.
- ⇒Có khả năng quản lý thời gian, đặt mục tiêu và cam kết hoàn thành.
- ⇒Có các chứng chỉ dành cho BA hoặc quản trị dự án là một lợi thế.
- ⇒Ưu tiên những ứng viên đã có kinh nghiệm làm phân tích nghiệp vụ cho các dự án thuộc mảng Ngân hàng, đặc biệt là Tín dụng.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_217, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #218: KỸ SƯ GP MICROSOFT (Công ty cổ phần dịch vụ công nghệ tin học HPT)
DECLARE @CId_218 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty cổ phần dịch vụ công nghệ tin học HPT');
IF @CId_218 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'KỸ SƯ GP MICROSOFT' AND CompanyID = @CId_218)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'KỸ SƯ GP MICROSOFT', N'MÔ TẢ CÔNG VIỆC:
- ⇒Triển khai các giải pháp hạ tầng Microsoft: AD, Exchange, SfB, M365 và Azure.
- ⇒Triển khai các dự án hoặc thực hiện các công việc liên quan đến mảng Microsoft khi có yêu cầu.
- ⇒Tham gia triển khai các dự án dịch vụ chuyên sâu, chuyển đổi hệ thống, xử lý sự cố, phối hợp với chuyên gia của hãng xử lý sự cố kỹ thuật cho khách hàng.
- ⇒Duy trì, quản lý khách hàng theo từng mảng thị trường thuộc ngành Ngân hàng, Tài chính, Chính phủ, Giáo dục, Y tế, Doanh nghiệp,...
- ⇒Tìm kiếm khách hàng kinh doanh các giải pháp dịch vụ CNTT: Tích hợp hệ thống/ An toàn, an ninh thông tin/ Tích hợp phần mềm/ Điện toán đám mây/ Dịch vụ CNTT/ Dịch vụ IT Outsourcing/ Dịch vụ gia công và phát triển phần mềm. (Ứng viên có thể chọn mảng chuyên môn có kinh nghiệm hoặc thế mạnh để kinh doanh)
- ⇒Tìm kiếm và phát triển thị trường mới. Tìm kiếm, tạo lập và phát triển mối quan hệ với khách hàng tiềm năng, chăm sóc khách hàng hiện có của công ty.
- ⇒Lập hồ sơ chào giá, hồ sơ chào thầu các dự án CNTT, theo dõi việc thực hiện hợp đồng.
- ⇒Phối hợp, quan hệ với các hãng CNTT trên thế giới là đối tác của công ty.', N'YÊU CẦU ỨNG VIÊN:
- ⇒Kiến thức windows server, AD, Exchange, Office 365 và Azure cơ bản.
- ⇒Có khái niệm về Microsoft licensing.
- ⇒Có khái niệm về network cơ bản.
- ⇒Hiểu biết về windows security là lợi thế.
- ⇒Kỹ năng đọc hiểu tiếng anh chuyên ngành.
- ⇒Kỹ năng soạn tài liệu, powper point.
- SALE IT
- ⇒Tốt nghiệp CĐ, ĐH chuyên ngành CNTT, QTKD,…; hoặc có kiến thức về kinh doanh trong ngành CNTT; hoặc có kinh nghiệm kinh doanh từ 1 năm trở lên trong các lĩnh vực liên quan như Telecom, ISP,…; hoặc có kinh nghiệm kinh doanh B2B, có đam mê và muốn phát triển sự nghiệp trong lĩnh vực CNTT.
- ⇒Ngoại hình khá, kỹ năng giao tiếp và thuyết trình tốt, năng động, tự tin, không ngại khó.
- ⇒Giao tiếp tiếng Anh tốt là 1 lợi thế.
- ⇒Chúng tôi cũng tìm kiếm tuyển dụng các ứng viên fresher tiềm năng tham gia chương trình đào tạo “nghề sales dự án CNTT” với những hỗ trợ như sau:
- + Đươc tham gia chương trình đào tạo (có lương) nghề kinh doanh dự án CNTT tại công ty trong 2 tháng.
- + Được đào tạo và thực hành các kỹ năng mềm và kỹ năng văn phòng như: Kỹ năng giao tiếp, kỹ năng thuyết phục, kỹ năng trình bày trước đám đông, kỹ năng đọc hợp đồng, thực hiện báo giá …
- + Được dẫn dắt để thực tập chăm sóc và phát triển khách hàng dựa trên những dự án thực tế.
- + Được training on job từ những chuyên gia hàng đầu tại công ty Công nghệ thông tin Top 5 tại Việt Nam.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_218, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #219: SECURITY ENGINEER (Công ty cổ phần dịch vụ công nghệ tin học HPT)
DECLARE @CId_219 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty cổ phần dịch vụ công nghệ tin học HPT');
IF @CId_219 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SECURITY ENGINEER' AND CompanyID = @CId_219)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SECURITY ENGINEER', N'MÔ TẢ CÔNG VIỆC:
- ⇒Trao đổi, tư vấn, thiết kế các giải pháp bảo mật, tích hợp hệ thống.
- ⇒Trình bày giới thiệu, demo các giải pháp bảo mật.
- ⇒Triển khai và xử lý các sự cố liên quan đến bảo mật.
- ⇒Làm việc với hãng / nhà cung cấp để tư vấn và triển khai các giải pháp bảo mật.
- ⇒Nghiên cứu, cập nhật công nghệ mới', N'YÊU CẦU ỨNG VIÊN:
- ⇒Tốt nghiệp Đại học chuyên ngành CNTT-DTVT hoặc các chuyên ngành có liên quan.
- ⇒Có ít nhất 02 năm kinh nghiệm trong lĩnh vực vận hành, thiết kế, triển khai các giải pháp về bảo mật và mạng máy tính.
- ⇒Có kinh nghiệm triển khai các thiết bị, giải pháp bảo mật của các hãng như Cisco, IBM, Check Point, Palo Alto, Fortinet, McAfee...
- ⇒Có chứng chỉ bảo mật (CEH, CCSE, PCSNE, NSE, CCNA/CCNP Security, Comptia Security+,…), chứng chỉ mạng của các hãng như Cisco, HPE…(CCNA; CCNP) là một lợi thế.
- ⇒Có khả năng trình bày và truyền đạt tốt', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_219, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #220: SYSTEM ENGINEER (Công ty cổ phần dịch vụ công nghệ tin học HPT)
DECLARE @CId_220 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty cổ phần dịch vụ công nghệ tin học HPT');
IF @CId_220 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SYSTEM ENGINEER' AND CompanyID = @CId_220)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SYSTEM ENGINEER', N'MÔ TẢ CÔNG VIỆC:
- ⇒Lập kế hoạch triển khai và triển khai hệ thống CNTT theo yêu cầu khách hàng.
- ⇒Bảo trì hệ thống máy chủ, lưu trữ, backup; hệ điều hành windows, linux, email, VMWare…
- ⇒Tiếp nhận, chẩn đoán và khắc phục sự cố liên quan đến hệ thống CNTT của khách hàng.
- ⇒Phối hợp với các nhóm kỹ thuật, các bộ phận nội bộ và Hãng, nhà cung cấp, nhà thầu phụ đáp ứng nhu cầu khách hàng.
- ⇒Xây dựng và cập nhật tài liệu hệ thống CNTT theo từng khách hàng liên quan đến máy chủ, lưu trữ, backup; hệ điều hành windows, linux, email, VMWare….
- ⇒Xây dựng môi trường và quản trị hệ thống cho khách hàng
- ⇒Báo cáo định kỳ theo tháng, quý và đề xuất phương án tối ưu trên từng hệ thống đang quản trị liên đến tài nguyên cấp phát và sử dụng.', N'YÊU CẦU ỨNG VIÊN:
- ⇒Tốt nghiệp ĐH, CĐ ngành CNTT, Công nghệ máy tính, Quản trị mạng.
- ⇒Có tối thiểu 2 năm kinh nghiệm trong việc tư vấn thiết kế hệ thống mạng LAN, WAN hoặc dịch vụ quản trị ủy quyền (Managed Service), triển khai, vận hành và hỗ trợ kỹ thuật.
- ⇒Ưu tiên có kinh nghiệm triển khai trên các thiết bị Server, Storage, thuộc các hãng công nghệ: IBM, HP, Dell, Cisco-UC, NetApp,  Microsoft, Symantec và các các giải pháp công nghệ liên quan về Microsoft, Virtualization, Operation System, Backup.
- ⇒Có chứng chỉ quốc tế hoặc tương đương MCSA, MCSE, AIX, VMWare, Linux.
- ⇒Ưu tiên ứng viên có kiến thức về AWS, Network cơ bản.
- ⇒Ưu tiên ứng viên có các chứng chỉ ITIL.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_220, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #221: NETWORD/ SYSTEM ENGINEER (Công ty cổ phần dịch vụ công nghệ tin học HPT)
DECLARE @CId_221 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty cổ phần dịch vụ công nghệ tin học HPT');
IF @CId_221 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NETWORD/ SYSTEM ENGINEER' AND CompanyID = @CId_221)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NETWORD/ SYSTEM ENGINEER', N'MÔ TẢ CÔNG VIỆC:
- ⇒Tham gia nghiên cứu các công nghệ, giải pháp mới, xây dựng các giải pháp kỹ thuật tân tiến cung cấp cho thị trường.
- ⇒Khảo sát và phân tích nhu cầu Khách hàng, tư vấn và đưa ra mô hình, giải pháp công nghệ thông tin phù hợp trong các lĩnh vực Network, System, Storage, Virtualization, Cloud…
- ⇒Hỗ trợ chuyên viên kinh doanh tư vấn bán hàng và giới thiệu sản phẩm, dịch vụ cho khách hàng.
- ⇒Đầu mối quan hệ với các nhà sản xuất, kênh phân phối để POC và xây dựng giải pháp, phương án kỹ thuật.
- ⇒Thực hiện các công việc phát triển sản phẩm và dịch vụ theo phân công.
- ⇒Thực hiện hồ sơ đấu thầu.', N'YÊU CẦU ỨNG VIÊN:
- ⇒Tốt nghiệp ĐH, CĐ ngành CNTT, Công nghệ máy tính, Quản trị mạng.
- ⇒Có tối thiểu 2 năm kinh nghiệm trong việc tư vấn thiết kế hệ thống mạng LAN, WAN hoặc dịch vụ quản trị ủy quyền (Managed Service), triển khai, vận hành và hỗ trợ kỹ thuật.
- ⇒Ưu tiên có kinh nghiệm triển khai trên các thiết bị Server, Storage, thuộc các hãng công nghệ: IBM, HP, Dell, Cisco-UC, NetApp,  Microsoft, Symantec và các các giải pháp công nghệ liên quan về Microsoft, Virtualization, Operation System, Backup
- ⇒Có chứng chỉ quốc tế hoặc tương đương MCSA, MCSE, AIX, VMWare, Linux
- ⇒Ưu tiên ứng viên có kiến thức về AWS, Network cơ bản.
- ⇒Ưu tiên ứng viên có các chứng chỉ ITIL
- ⇒Tiếng anh giao tiếp khá.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_221, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #222: CHUYÊN VIÊN PHÁT TRIỂN ỨNG DỤNG (Công ty VIETBANK)
DECLARE @CId_222 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VIETBANK');
IF @CId_222 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN PHÁT TRIỂN ỨNG DỤNG' AND CompanyID = @CId_222)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN PHÁT TRIỂN ỨNG DỤNG', N'MÔ TẢ CÔNG VIỆC:
- Triển khai PTUD các dự án thuộc Ngân hàng số.
- Phối hợp phân tích hiện trạng kỹ thuật hệ thống và đưa ra giải pháp đáp ứng yêu cầu nghiệp vụ của dự án.
- Bảo trì và phát triển hệ thống sau khi triển khai dự án.
- Nghiên cứu áp dụng các công nghệ tiên tiến, gia tăng tiện ích và nâng cao hiệu quả sử dụng hệ thống cho khách hàng.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp đại học, chuyên ngành có liên quan: Công nghệ Thông tin
- Có kiến thức về lập trình các ngôn ngữ Back end (java, react…) & front end (mobile)', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_222, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #223: CHUYÊN VIÊN PHÂN TÍCH DỮ LIỆU (Công ty VIETBANK)
DECLARE @CId_223 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VIETBANK');
IF @CId_223 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN PHÂN TÍCH DỮ LIỆU' AND CompanyID = @CId_223)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN PHÂN TÍCH DỮ LIỆU', N'MÔ TẢ CÔNG VIỆC:
- Tiếp nhận và phân tích yêu cầu nghiệp vụ các dự án thuộc Khối CNTT.
- Đề xuất mô hình, giải pháp dựa trên phân tích yêu cầu nghiệp vụ, từ đó mô tả, khái quát yêu cầu thành tài liệu phân tích nghiệp vụ.
- Thực hiện xác nhận kết quả thực hiện từ Phòng Phát triển ứng dụng đáp ứng yêu cầu của Phòng ban nghiệp vụ.
- Hoạt động như một cầu nối giữa các các phòng ban nghiệp vụ, với Phòng Phát triển ứng dụng về các dự án phần mềm', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp đại học, chuyên ngành có liên quan: Công nghệ Thông tin
- Có kiến thức về phân tích dữ liệu, data…
- ​', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_223, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #224: CHUYÊN VIÊN QUẢN TRỊ HỆ THỐNG (Công ty VIETBANK)
DECLARE @CId_224 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VIETBANK');
IF @CId_224 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN QUẢN TRỊ HỆ THỐNG' AND CompanyID = @CId_224)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN QUẢN TRỊ HỆ THỐNG', N'MÔ TẢ CÔNG VIỆC:
- Quản trị và vận hành hệ thống Middleware ( MQ, Tomcat, IIS, WAS…), hệ thống máy chủ Power, x86….Quản trị hạ tầng trên nền tảng Cloud (AWS, Azure, GCP, OCI…)
- Phối hợp đối tác khắc phục kịp thời các sự cố xảy ra trong quá trình vận hành các hệ thống. Lập kế hoạch bảo trì, cập nhật các phiên bản phần mềm mới nhất.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp đại học, chuyên ngành có liên quan: Công nghệ Thông tin
- Có kiến thức về mạng, bảo mật thông tin, các nền tảng ứng dụng cơ bản và hệ điều hành máy chủ.
- Từng tham gia các khóa học (Cisco, Microsoft, Linux, Security) là một lợi thế
- ​', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_224, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #225: CHUYÊN VIÊN QUẢN TRỊ CƠ SỞ DỮ LIỆU (CSDL) (Công ty VIETBANK)
DECLARE @CId_225 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VIETBANK');
IF @CId_225 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CHUYÊN VIÊN QUẢN TRỊ CƠ SỞ DỮ LIỆU (CSDL)' AND CompanyID = @CId_225)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CHUYÊN VIÊN QUẢN TRỊ CƠ SỞ DỮ LIỆU (CSDL)', N'MÔ TẢ CÔNG VIỆC:
- Quản lý hoạt động của hệ thống CSDL toàn ngân hàng bao gồm các loại CSDL: Oracle, SQL server, MySQL, …
- Giám sát hoạt động các hệ thống CSDL và máy chủ CSDL, nhằm đảm bảo cung cấp tính khả dụng.
- Phối hợp với các bên liên quan để phân tích chẩn đoán sự cố, giải quyết lỗi phát sinh liên quan hệ thống CSDL.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp đại học, chuyên ngành có liên quan: Công nghệ Thông tin.
- Có chứng chỉ OCA, OCP của Oracle, MS SQL Server hoặc tương đương là một lợi thế
- Có kiến ​​thức nhưng không giới hạn về MySQL, MongoDB, …Có kiến ​​thức về giải pháp Oracle HA, Oracle RAC, Oracle Data Guard, replication, v.v.Có kiến thức về hệ điều hành máy chủ, mạng, bảo mật thông tin
- ​', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_225, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #226: NHÂN VIÊN TRIỂN KHAI HỆ THỐNG (SYSTEM ENGINEER) (Công ty FPT Information System HCM)
DECLARE @CId_226 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT Information System HCM');
IF @CId_226 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN TRIỂN KHAI HỆ THỐNG (SYSTEM ENGINEER)' AND CompanyID = @CId_226)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN TRIỂN KHAI HỆ THỐNG (SYSTEM ENGINEER)', N'MÔ TẢ CÔNG VIỆC:
- Phụ trách thiết kế và đề xuất các giải pháp phần cứng theo yêu cầu của khách hàng;
- Làm việc với các bộ phận khác của Công ty để hỗ trợ thiết kế và đề xuất các kiến trúc hệ thống cho các giải pháp tổng thể khác;
- Chuẩn bị và thực hiện tư vấn giải pháp, bao gồm thuyết trình, demo và PoC;
- Hỗ trợ đội kinh doanh trong tiếp xúc với khách hàng;
- Chuẩn bị các đề xuất giải pháp kỹ thuật cho các khách hàng;
- Làm việc với các bộ phận nội bộ của Công ty để đáp ứng các yêu cầu của khách hàng.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu;
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau;
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng,..;
- Môi trường làm việc thân thiện, năng động;
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm;
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Du lịch/nghỉ mát cùng công ty hàng năm;
- 15 ngày phép/năm và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng cuối năm;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc các chuyên ngành liên quan.
- Ưu tiên có kinh nghiệm làm việc trong lĩnh vực thiết kế và đề xuất giải pháp phần cứng.
- Kinh nghiệm thực tế và có kiến thức vững về máy chủ, thiết bị lưu trữ, và các platform liên quan (IBM, Oracle, HP)
- Kinh nghiệm thực tế và kiến thức vững về các Hệ điều hành máy chủ (Windows, Unix, Linux,...).
- Có kiến thức về vận hành máy chủ ảo;
- Kỹ năng giao tiếp tốt;
- Khả năng phân tích và giải quyết vấn đề tốt;
- Có thể đi công tác trong/ ngoài nước để làm việc với khách hàng;
- Có khả năng sử dụng tiếng Anh là một lợi thế', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_226, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #227: SECURITY ENGINEER (Công ty FPT Information System HCM)
DECLARE @CId_227 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT Information System HCM');
IF @CId_227 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SECURITY ENGINEER' AND CompanyID = @CId_227)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SECURITY ENGINEER', N'MÔ TẢ CÔNG VIỆC:
- Thiết kế, xây dựng mô hình hệ thống bảo mật theo nhu cầu khách hàng.
- Tư vấn các giải pháp bảo mật.
- Triển khai và xử lý các sự cố liên quan đến bảo mật.
- Làm việc với Hãng/ nhà cung cấp để tư vấn và triển khai các giải pháp bảo mật.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mức lương thỏa thuận theo năng lực
- Tham gia phát triển, học hỏi với các dự án triệu đô, onsite/công tác nước ngoài;
- Tham gia đào tạo và được đào tạo nghiệp vụ nâng cao;
- 15 ngày phép/năm và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Bảo hiểm FPT Care cho bản thân và gia đình;
- Các hoạt động teambuilding, nghỉ mát hàng năm;
- Khám sức khỏe định kỳ;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc các chuyên ngành liên quan.
- Thành thạo ít nhất một trong những hệ điều hành: Unix, Linux, Red Hat.
- Hiểu biết một trong các ngôn ngữ lập trình: PHP, .NET, Python, Java…
- Có kiến thức về các giải pháp bảo mật.
- Có khả năng trình bày và truyền đạt tốt.
- Ưu tiên có kinh nghiệm tư vấn hoặc triển khai các giải pháp bảo mật cho doanh nghiệp.
- Ưu tiên có những chứng chỉ bảo mật (CEH, PCSNE, NSE, CCNA/CCNP Security, CompTIA Security+,…)
- Ưu tiên có thể sử dụng tiếng anh', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_227, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #228: NV TƯ VẤN PHẦN MỀM (PRE-SALES) (Công ty FPT Information System HCM)
DECLARE @CId_228 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT Information System HCM');
IF @CId_228 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NV TƯ VẤN PHẦN MỀM (PRE-SALES)' AND CompanyID = @CId_228)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NV TƯ VẤN PHẦN MỀM (PRE-SALES)', N'MÔ TẢ CÔNG VIỆC:
- Khảo sát nhu cầu; phân tích; tư vấn và đưa ra mô hình, giải pháp công nghệ thông tin phù hợp.
- Phối hợp với bộ phận kinh doanh/bộ phận sản xuất giới thiệu và tư vấn sản phẩm, dịch vụ cho khách hàng.
- Lập hồ sơ giải pháp, thiết kế tổng thể, lập dự toán cho dự án.
- Phối hợp với các bộ phận liên quan trong quy trình thầu dự án.
- Nghiên cứu, đề xuất giải pháp mới

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Được khám sức khỏe định kỳ;
- Du lịch/nghỉ mát cùng công ty hàng năm.
- 12 ngày phép/năm, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp ĐH/CĐ chuyên Ngành CNTT hoặc có liên quan
- Có kinh nghiệm ở vị trí tương đương hoặc vị trí BA, Triển khai phần mềm
- Ưu tiên có khả năng nắm bắt nhanh các sản phẩm phần mềm
- Có kỹ năng giao tiếp tốt, trình bày thuyết phục, giải quyết tình huống,...
- Có kỹ năng viết và trình bày tài liệu kỹ thuật rõ ràng, mạch lạc.
- Có khả năng đi công tác.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_228, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #229: NHÂN VIÊN TƯ VẤN GIẢI PHÁP CLOUD (Công ty FPT Information System HCM)
DECLARE @CId_229 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT Information System HCM');
IF @CId_229 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN TƯ VẤN GIẢI PHÁP CLOUD' AND CompanyID = @CId_229)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN TƯ VẤN GIẢI PHÁP CLOUD', N'MÔ TẢ CÔNG VIỆC:
- Tư vấn các giải pháp trên nền tảng điện toán đám mây (Azure/ AWS) phù hợp cho khách hàng.
- Phụ trách chính việc triển khai giải pháp cloud, sản phẩm mang lại hiệu quả cao nhất.
- Tiếp nhận nghiên cứu, phối hợp các đối tác về phần mềm để thử nghiệm phát triển kinh doanh trên nền tảng điện toán đám mây.
- Phối hợp với trưởng nhóm, tư vấn, chọn giải pháp phù hợp trên nền tảng Azure cho khách hàng & Account Manager.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Được khám sức khỏe định kỳ;
- Du lịch/nghỉ mát cùng công ty hàng năm.
- 12 ngày phỉ phép, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp đại học chuyên ngành Công nghệ thông tin hoặc có liên quan
- Có hiểu biết và đam mê về hệ thống Điện toán đám mây của Microsoft Azure hoặc AWS.
- Có hiểu biết cơ bản về hệ điều hành, hệ thống mạng, bảo mật, các kiến trúc hệ thống phần cứng.
- Có kiến thức nền tảng về Networking TCP/IP và Security Firewall
- Có kiến thức nền tảng hệ điều hành :  Windows/Linux/Unix.
- Có kiến thức về hệ quản trị cơ sở dữ liệu: SQL, NoSQL, MongoDB
- Có kinh nghiệm triển khai các dịch vụ máy chủ cơ bản như: Web Services, FTP Service, HA Proxy, LoadBalancing, Clustering, …', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_229, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #230: NHÂN VIÊN TƯ VẤN GIẢI PHÁP (PHẦN CỨNG) (Công ty FPT Information System HCM)
DECLARE @CId_230 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT Information System HCM');
IF @CId_230 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN TƯ VẤN GIẢI PHÁP (PHẦN CỨNG)' AND CompanyID = @CId_230)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN TƯ VẤN GIẢI PHÁP (PHẦN CỨNG)', N'MÔ TẢ CÔNG VIỆC:
- Phân tích nhu cầu của khách hàng, tư vấn và đề xuất giải pháp phù hợp với nhu cầu của khách hàng.
- Chuẩn bị tài liệu trình bày giải pháp cho khách hàng. xây dựng hồ sơ giải pháp, thiết kế tổng thể, lập dự toán, làm hồ sơ thầu
- Tham gia nghiên cứu các giải pháp và công nghệ mới
- Một số công việc khác sẽ trao đổi trong lúc phỏng vấn

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Được khám sức khỏe định kỳ;
- Du lịch/nghỉ mát cùng công ty hàng năm.
- 12 ngày phỉ phép, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp đại học chuyên ngành Công nghệ thông tin, Điện tử Viễn thông hoặc có liên quan
- Có kiến thức và kinh nghiệm về thiết kế, triển khai Hạ tầng, công nghệ mạng, voice, máy chủ, ảo hóa, bảo mật…
- Có khả năng giao tiếp, trình bày tốt
- Đam mê công nghệ, học hỏi nhanh các công nghệ mới
- Có kinh nghiệm làm việc với các cơ quan nhà nước là một lợi thế', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_230, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #231: NHÂN VIÊN TRIỂN KHAI PHẦN MỀM (Công ty FPT Information System HCM)
DECLARE @CId_231 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT Information System HCM');
IF @CId_231 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN TRIỂN KHAI PHẦN MỀM' AND CompanyID = @CId_231)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN TRIỂN KHAI PHẦN MỀM', N'MÔ TẢ CÔNG VIỆC:
- Tư vấn, triển khai, cài đặt hệ thống phần mềm cho các Dự án về Y tế, Chính phủ điện tử, Doanh nghiệp,…
- Giới thiệu, hướng dẫn và hỗ trợ sử dụng phần mềm sau khi triển khai.
- Kiểm tra phần mềm, đảm bảo chất lượng hệ thống khi triển khai.
- Đào tạo hướng dẫn khách hàng sử dụng phần mềm của công ty.
- Hỗ trợ khách hàng trực tiếp, tận nơi, khi khách hàng có gặp khó khăn trong việc vận hành phần mềm.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..
- Môi trường làm việc thân thiện, năng động
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Du lịch/nghỉ mát cùng công ty hàng năm.
- 12 ngày phỉ phép, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc có liên quan
- Kỹ năng giao tiếp tốt, năng động, phân tích đàm phán, giải quyết vấn đề tốt.
- Có khả năng làm việc độc lập và hoàn thành công việc đúng kế hoạch và hiệu quả
- Khả năng làm việc dưới áp lực cao, làm việc theo nhóm và làm việc độc lập
- Ưu tiên có kinh nghiệm triển khai phần mềm
- Ưu tiên có kiến thức cơ bản về cơ sở dữ liệu SQL Server', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_231, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #232: LẬP TRÌNH VIÊN JAVA (Công ty FPT Information System HCM)
DECLARE @CId_232 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT Information System HCM');
IF @CId_232 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'LẬP TRÌNH VIÊN JAVA' AND CompanyID = @CId_232)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'LẬP TRÌNH VIÊN JAVA', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phân tích, thiết kế và phát triển các dự án phần mềm;
- Tiếp cận và phát triển sản phẩm trên nền tảng Cloud Computing và Microservices;
- Xây dựng và chỉnh sửa các module, tính năng theo yêu cầu;
- Nghiên cứu công nghệ mới, áp dụng cải tiến business framework;
- Được tham gia toàn bộ quy trình phát triển phần mềm;
- Cơ hội phát triển bản thân, trở thành Team Leader trong tương lai.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: từ thứ Hai tới thứ Sáu;
- Cơ hội làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau;
- Cơ hội học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..;
- Môi trường làm việc thân thiện, năng động;
- Tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Khám sức khỏe định kỳ;
- Du lịch/nghỉ mát cùng công ty hàng năm;
- 12 ngày phỉ phép, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc tương đương;
- Có kinh nghiệm làm việc với các dự án thực tế trên nền tảng Java web;
- Sử dụng thành thạo một trong các hệ quản trị cơ sở dữ liệu MySQL, SQL Server;
- Kinh nghiệm làm việc với Spring, Spring Boot, Angular;
- Có hiểu biết mô hình MVC, kiến trúc SOA, Microservices là một lợi thế;
- Có kiến thức về phân tích thiết kế lập trình và quy trình phát triển phần mềm là lợi thế ưu tiên;
- Có khả năng làm việc độc lập và teamwork.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_232, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #233: LẬP TRÌNH VIÊN .NET (Công ty FPT Information System HCM)
DECLARE @CId_233 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT Information System HCM');
IF @CId_233 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'LẬP TRÌNH VIÊN .NET' AND CompanyID = @CId_233)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'LẬP TRÌNH VIÊN .NET', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phân tích, thiết kế và phát triển các dự án phần mềm;
- Tiếp cận và phát triển sản phẩm trên nền tảng Cloud Computing và Microservices;
- Xây dựng và chỉnh sửa các module, tính năng theo yêu cầu;
- Nghiên cứu công nghệ mới, áp dụng cải tiến business framework;
- Được tham gia toàn bộ quy trình phát triển phần mềm;
- Cơ hội phát triển bản thân, trở thành Team Leader trong tương lai.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: từ thứ Hai tới thứ Sáu;
- Cơ hội làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau;
- Cơ hội học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng..;
- Môi trường làm việc thân thiện, năng động;
- Tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm.
- Tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Khám sức khỏe định kỳ;
- Du lịch/nghỉ mát cùng công ty hàng năm;
- 12 ngày phỉ phép, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng KPI;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành Công nghệ thông tin hoặc có liên quan;
- Thành thạo C#, ASP.NET và .NET Core framework, MS SQL Server;
- Có kiến thức và tư duy lập trình hướng đối tượng (OOP);
- Ưu tiên có kinh nghiệm với HTML5, CSS, JavaScript, Boostrap, Webservices; Angular/ReactJS;
- Ưu tiên có kiến thức về phân tích thiết kế lập trình và quy trình phát triển phần mềm;
- Có khả năng nghiên cứu và nắm bắt các công nghệ mới;
- Khả năng tiếng anh đọc hiểu tốt, giao tiếp căn bản;', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_233, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #234: KỸ SƯ MẠNG MÁY TÍNH (NETWORK ENGINEER) (Công ty FPT Information System HCM)
DECLARE @CId_234 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT Information System HCM');
IF @CId_234 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'KỸ SƯ MẠNG MÁY TÍNH (NETWORK ENGINEER)' AND CompanyID = @CId_234)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'KỸ SƯ MẠNG MÁY TÍNH (NETWORK ENGINEER)', N'MÔ TẢ CÔNG VIỆC:
- Phụ trách thiết kế và đề xuất các giải pháp phần cứng theo yêu cầu của khách hàng;
- Nghiên cứu, cập nhật các hệ thống, giải pháp công nghệ thông tin: Hệ thống mạng (R&S, Wireless, UC, Network Virtualization, Network Security);
- Triển khai hệ thống, giải pháp cho khách hàng, Công ty;
- Xây dựng tài liệu hỗ trợ kỹ thuật cho dự án, khách hàng;

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu;
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau;
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng,..;
- Môi trường làm việc thân thiện, năng động;
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm;
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Du lịch/nghỉ mát cùng công ty hàng năm;
- 12 ngày phép/năm, 03 ngày nghỉ mát và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng cuối năm;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.A
- Đào tạo, chuyển giao công nghệ cho người sử dụng.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc các chuyên ngành liên quan.
- Có kiến thức về hạ tầng phần cứng: mạng, máy chủ, lưu trữ, OS, ứng dụng hệ thống, cơ sở dữ liệu, các giải pháp ứng dụng: ảo hóa, quản trị, bảo mật…
- Ưu tiên ứng viên có bằng CCNA Voice, VCA-NA/VCP-NV
- Có thể đi công tác trong/ ngoài nước để làm việc với khách hàng
- Ngoại ngữ: Thành thạo Tiếng Anh.
- Có kinh nghiệm triển khai hệ thống CNTT; làm về các sản phẩm công nghệ mạng (Cisco, Juniper, HP, Dell, Bluecoat…) Có kinh nghiệm triển khai các dự án hạ tầng mạng', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_234, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #235: BUSINESS ANALYST (Công ty FPT Information System HCM)
DECLARE @CId_235 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT Information System HCM');
IF @CId_235 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'BUSINESS ANALYST' AND CompanyID = @CId_235)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'BUSINESS ANALYST', N'MÔ TẢ CÔNG VIỆC:
- Tham gia các dự án phần mềm, tiếp nhận, phân tích và chủ động tư vấn các yêu cầu về nghiệp vụ lĩnh vực liên quan Quy trình quản lý dự án.
- Lập và chuẩn bị các tài liệu, hồ sơ cho yêu cầu phát triển và chuyển cho bộ phận lập trình thực hiện.
- Tìm hiểu, nắm bắt các quy trình, quy định nghiệp vụ phải tuân thủ.
- Kiểm soát việc đáp ứng yêu cầu nghiệp vụ của các bộ phận khác khi phát triển ứng dụng, đào tạo cho các thành viên dự án và những bên liên quan đều hiểu nghiệp vụ

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: Thứ Hai – Thứ Sáu;
- Được làm việc với các doanh nghiệp, tập đoàn trong và ngoài nước ở nhiều lĩnh vực khác nhau;
- Được học hỏi, đào tạo và tham gia vào các dự án lớn theo xu hướng công nghệ 4.0 trong lĩnh vực: Chính phủ, Y tế 4.0, SmartCity, Doanh nghiệp, Ngân hàng,..;
- Môi trường làm việc thân thiện, năng động;
- Được tham gia bảo hiểm đầy đủ theo quy định của pháp luật & Khám sức khỏe định kỳ hàng năm;
- Được tham gia bảo hiểm FPTCare cho bản thân và gia đình;
- Du lịch/nghỉ mát cùng công ty hàng năm;
- 15 ngày phép/năm và các ngày nghỉ Lễ theo quy định;
- Lương tháng 13 và thưởng cuối năm;
- Xem xét tăng lương hàng năm;
- Tham gia các hoạt động văn hoá, sự kiện hấp dẫn của Công ty FPT IS và Tập đoàn FPT.
- Liên hệ Bộ phận Tuyển dụng
- Lô B3, đường Sáng Tạo, khu E-Office, khu chế xuất Tân Thuận, Quận 7, Tp.HCM', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Đại học chuyên ngành CNTT hoặc có liên quan
- Có ít nhất 01 năm kinh nghiệm trở lên ở vị trí tương đương
- Hiểu biết về quy trình nghiệp vụ, sản phẩm, dịch vụ, ứng dụng công nghệ là một lợi thế
- Nắm vững các kỹ năng thu thập, phân tích nghiệp vụ
- Khả năng phân tích, xử lý vấn đề, diễn đạt vấn đề từ tổng quát đến cụ thể chi tiết mạch lạc, rõ ràng.
- Tư duy logic tốt, nhanh nhạy, tinh thần trách nhiệm cao với công việc, thái độ làm việc tích cực.Tiếng Anh tốt là một lợi thế', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_235, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #236: THỰC TẬP SINH CÔNG NGHỆ THÔNG TIN VNW (Công ty HCL)
DECLARE @CId_236 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty HCL');
IF @CId_236 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'THỰC TẬP SINH CÔNG NGHỆ THÔNG TIN VNW' AND CompanyID = @CId_236)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'THỰC TẬP SINH CÔNG NGHỆ THÔNG TIN VNW', N'MÔ TẢ CÔNG VIỆC:
- First Career là chương trình tuyển chọn Thực tập sinh/ Fresher đang tìm kiếm cơ hội phát triển sự nghiệp toàn cầu trong lĩnh vực Dịch vụ Công nghệ, được tổ chức bởi Công ty Công nghệ Toàn cầu HCL Technologies. Chương trình đào tạo - tuyển dụng HCL First Career 2022 sẽ trang bị cho các bạn sinh viên năm 3/ năm cuối - mới tốt nghiệp những kỹ năng thực tế cần thiết để phát triển sự nghiệp quốc tế chuyên nghiệp, bao gồm cả kiến thức công nghệ và kỹ năng giao tiếp Tiếng Anh.
- Quy trình tuyển chọn:
- Vòng 1: Tham gia làm test ONLINE đánh giá năng lực Tiếng Anh & Kỹ thuật
- Vòng 2: Phỏng vấn đầu vào Chuyên Môn Của Bạn

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Cơ hội trở thành nhân viên chính thức với mức lương cực kì hấp dẫn, thưởng tháng 13 và thưởng review KPI hàng quý
- Bảo hiểm theo quy định, bảo hiểm sức khỏe Bảo Việt cho cả gia đình của HCL dành cho nhân viên chính thức
- Thời gian làm việc linh hoạt: thứ 2-6
- 18 ngày phép/ năm
- Cơ hội onsite dự án quốc tế
- Được đào tạo kiến thức công nghệ và tham gia các lớp tiếng anh MIỄN PHÍ trong môi trường làm việc quốc tế chuyên nghiệp, thực tập On The Job Training 3-6 tháng (trợ cấp thực tập 5-6M)', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên khối ngành công nghệ năm cuối/ đã tốt nghiệp có thể đi làm full-time
- Có kiến thức tốt thuộc một trong các chuyên ngành: IT/ CYBER SECURITY/ TESTING/ TELECOMMUNICATIONS/ DATA ENGINEERING…
- Điểm trung bình tích lũy từ 2.5/4
- Khả năng giao tiếp, đọc hiểu Tiếng Anh', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_236, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #237: THỰC TẬP SINH ĐIỆN - ĐIỆN TỬ VMW (Công ty HCL)
DECLARE @CId_237 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty HCL');
IF @CId_237 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'THỰC TẬP SINH ĐIỆN - ĐIỆN TỬ VMW' AND CompanyID = @CId_237)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'THỰC TẬP SINH ĐIỆN - ĐIỆN TỬ VMW', N'MÔ TẢ CÔNG VIỆC:
- First Career là chương trình tuyển chọn Thực tập sinh/ Fresher đang tìm kiếm cơ hội phát triển sự nghiệp toàn cầu trong lĩnh vực Dịch vụ Công nghệ, được tổ chức bởi Công ty Công nghệ Toàn cầu HCL Technologies. Chương trình đào tạo - tuyển dụng HCL First Career 2022 sẽ trang bị cho các bạn sinh viên năm 3/ năm cuối - mới tốt nghiệp những kỹ năng thực tế cần thiết để phát triển sự nghiệp quốc tế chuyên nghiệp, bao gồm cả kiến thức công nghệ và kỹ năng giao tiếp Tiếng Anh.
- Quy trình tuyển chọn:
- Vòng 1: Tham gia làm test ONLINE đánh giá năng lực Tiếng Anh & Kỹ thuật
- Vòng 2: Phỏng vấn đầu vào Chuyên Môn Của Bạn

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Cơ hội trở thành nhân viên chính thức với mức lương cực kì hấp dẫn, thưởng tháng 13 và thưởng review KPI hàng quý
- Bảo hiểm theo quy định, bảo hiểm sức khỏe Bảo Việt cho cả gia đình của HCL dành cho nhân viên chính thức
- Thời gian làm việc linh hoạt: thứ 2-6
- 18 ngày phép/ năm
- Cơ hội onsite dự án quốc tế
- Được đào tạo kiến thức công nghệ và tham gia các lớp tiếng anh MIỄN PHÍ trong môi trường làm việc quốc tế chuyên nghiệp, thực tập On The Job Training 3-6 tháng (trợ cấp thực tập 5-6M)
- Các bạn có thể tham khảo thêm thông tin về HCL Technologies và HCL Vietnam tại:
- LinkedIn: https://www.linkedin.com/company/hclvietnam/
- Website: https://www.hclvietnam.com/
- https://www.hcltech.com/
- Đính kèm:
- HCL - THUC TAP SINH ?IEN - ?IEN TU VMW.docx
- HCL - TTS.docx', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên khối ngành công nghệ năm cuối/ đã tốt nghiệp có thể đi làm full-time
- Có kiến thức tốt thuộc một trong các chuyên ngành: ELECTRONICS & ELECTRICAL/ AUTOMATION/ TELECOMMUNICATIONS...
- Điểm trung bình tích lũy từ 2.5/4
- Khả năng giao tiếp, đọc hiểu Tiếng Anh', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_237, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #238: PHP, Android, iOS, ReactJS, Tester) (Công ty SHAREWORK)
DECLARE @CId_238 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty SHAREWORK');
IF @CId_238 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'PHP, Android, iOS, ReactJS, Tester)' AND CompanyID = @CId_238)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'PHP, Android, iOS, ReactJS, Tester)', N'MÔ TẢ CÔNG VIỆC:
- Được đào tạo và tham gia vào các dự án thực tế của công ty', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối ngành CNTT, Khoa học máy tính hoặc các ngành liên quan
- Tiếng Anh là điểm cộng', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_238, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #239: Lập trình viên .NET (Fresher) (Công ty SHAREWORK)
DECLARE @CId_239 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty SHAREWORK');
IF @CId_239 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Lập trình viên .NET (Fresher)' AND CompanyID = @CId_239)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Lập trình viên .NET (Fresher)', N'MÔ TẢ CÔNG VIỆC:
- Thực hiện các dự án phát triển các ứng dụng Web Application
- Làm việc về SQL Programming và tối ưu SQL.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên tốt nghiệp/sắp tốt nghiệp ngành CNTT, Khoa học máy tính hoặc các ngành liên quan
- Dưới 1 năm kinh nghiệm ở vị trí tương đương', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_239, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #240: Lập trình viên Embedded (Fresher) (Công ty SHAREWORK)
DECLARE @CId_240 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty SHAREWORK');
IF @CId_240 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Lập trình viên Embedded (Fresher)' AND CompanyID = @CId_240)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Lập trình viên Embedded (Fresher)', N'MÔ TẢ CÔNG VIỆC:
- Tham gia vào phân tích yêu cầu, thiết kế
- Tham gia phát triển phần mềm trong hệ thống dựa trên Linux / Android cho Đa phương tiện xe hơi', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên tốt nghiệp/sắp tốt nghiệp ngành CNTT, Khoa học máy tính hoặc các ngành liên quan
- Dưới 1 năm kinh nghiệm ở vị trí tương đương
- Kỹ thuật yêu cầu: C/C++, OOP design
- Có tiếng Anh là điểm cộng
- Hỗ trợ kiểm tra, gỡ lỗi, bảo trì và giải quyết vấn đề.', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_240, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #241: Lập trình viên ReactJS (Fresher) (Công ty SHAREWORK)
DECLARE @CId_241 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty SHAREWORK');
IF @CId_241 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Lập trình viên ReactJS (Fresher)' AND CompanyID = @CId_241)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Lập trình viên ReactJS (Fresher)', N'MÔ TẢ CÔNG VIỆC:
- Viết mã sử dụng để phát triển giao diện người dùng động cho các nền tảng khác nhau
- Tối ưu hóa các yếu tố giao diện người dùng để tối đa hóa hiệu suất trên các thiết bị và trình duyệt khác nhau', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên tốt nghiệp/sắp tốt nghiệp ngành CNTT, Khoa học máy tính hoặc các ngành liên quan
- Dưới 1 năm kinh nghiệm ở vị trí tương đương', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_241, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #242: Lập trình viên React Native (Fresher) (Công ty SHAREWORK)
DECLARE @CId_242 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty SHAREWORK');
IF @CId_242 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Lập trình viên React Native (Fresher)' AND CompanyID = @CId_242)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Lập trình viên React Native (Fresher)', N'MÔ TẢ CÔNG VIỆC:
- Xây dựng giao diện người dùng trên cả hai nền tảng di động
- Tận dụng các API gốc để tích hợp sâu với cả hai nền tảng', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên tốt nghiệp/sắp tốt nghiệp ngành CNTT, Khoa học máy tính hoặc các ngành liên quan
- Dưới 1 năm kinh nghiệm ở vị trí tương đương', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_242, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #243: Lập trình viên PHP (Fresher) (Công ty SHAREWORK)
DECLARE @CId_243 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty SHAREWORK');
IF @CId_243 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Lập trình viên PHP (Fresher)' AND CompanyID = @CId_243)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Lập trình viên PHP (Fresher)', N'MÔ TẢ CÔNG VIỆC:
- Xây dựng trang web hoặc ứng dụng bằng ngôn ngữ lập trình PHP
- Phân tích các yêu cầu và đưa ra giải pháp, kiến trúc tối ưu', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên tốt nghiệp/sắp tốt nghiệp ngành CNTT, Khoa học máy tính hoặc các ngành liên quan
- Dưới 1 năm kinh nghiệm ở vị trí tương đương
- Kỹ thuật yêu cầu: Laravel, HTML, PHP và MySQL
- Có tiếng Anh là điểm cộng
- Lập kế hoạch, ước tính, viết mã, duyệt mã, triển khai và viết tài liệu kỹ thuật.', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_243, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #244: Tester (Manual/Automation) (Công ty SHAREWORK)
DECLARE @CId_244 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty SHAREWORK');
IF @CId_244 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Tester (Manual/Automation)' AND CompanyID = @CId_244)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Tester (Manual/Automation)', N'MÔ TẢ CÔNG VIỆC:
- Đọc hiểu và phân tích yêu cầu dự án
- Lập kế hoạch test, thiết kế test case, checklist, chuẩn bị dữ liệu test cho các dự án được giao', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên tốt nghiệp/sắp tốt nghiệp ngành CNTT, Khoa học máy tính hoặc các ngành liên quan
- Dưới 1 năm kinh nghiệm ở vị trí tương đương
- Manual/Automation
- Tiếng Anh
- Thực hiện Kiểm thử cho web/app, quản lý & báo cáo kết quả kiểm thử.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_244, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #245: Nhân viên hỗ trợ hành chính - logistics (Công ty SHAREWORK)
DECLARE @CId_245 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty SHAREWORK');
IF @CId_245 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên hỗ trợ hành chính - logistics' AND CompanyID = @CId_245)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên hỗ trợ hành chính - logistics', N'MÔ TẢ CÔNG VIỆC:
- Xử lý những vấn đề liên quan đến tình trạng lô hàng
- Liên hệ với nhà cung cấp và nhân viên giao nhận để kiểm tra tình trạng lô hàng
- Hỗ trợ quản lý dự án các công việc như báo cáo rủi ro, báo cáo theo dõi ngân sách / nguồn lực /… của dự án
- Giao tiếp với khách hàng nước ngoài và điều phối dự án để cập nhật tình trạng và thông tin dự án', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên tốt nghiệp/sắp tốt nghiệp ngành Ngôn ngữ Nhật, Logistics hoặc các ngành liên quan
- Năng lực Nhật ngữ từ JLPT N3 trở lên hoặc tương đương
- Nếu có tiếng Anh là điểm cộng
- Hiểu biết về SAP là điểm cộng
- Sử dụng thành thạo MS Office.
- Kiểm tra các chứng từ vận chuyển (vận đơn, hóa đơn, v.v.)
- Hỗ trợ quản lý dự án báo cáo rủi ro, ngân sách dự án hoặc nguồn lực
- Giao tiếp với khách hàng nước ngoài và điều phối dự án để biết tình trạng dự án và cập nhật thông tin.
- Hỗ trợ dự án
- Sinh viên tốt nghiệp/sắp tốt nghiệp ngành Ngôn ngữ Anh hoặc các ngành liên quan
- Tiếng Anh tốt 4 kỹ năng
- Thành thạo MS Office
- Có khả năng làm việc độc lập, ham học hỏi
- Tinh thần làm việc nhóm cao.
- Tên đơn vị: Công ty Công Nghệ SHAREWORK
- Người đại diện: Nguyễn Thị Kiều Quyên
- Chức vụ: Giám đốc điều hành
- Địa chỉ: 55 – 57 Bàu Cát 4, Phường 14, Quận Tân Bình, Tp. Hồ Chí Minh', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_245, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #246: Nhân viên Sale – Chăm sóc khách hàng (Công ty GETJOB & TECHSEED)
DECLARE @CId_246 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty GETJOB & TECHSEED');
IF @CId_246 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên Sale – Chăm sóc khách hàng' AND CompanyID = @CId_246)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên Sale – Chăm sóc khách hàng', N'MÔ TẢ CÔNG VIỆC:
- Tìm kiếm nguồn khách hàng offline và online
- Chăm sóc & sale KH từ fanpage công ty – Khách hàng được công ty giao
- Tư vấn các gói dịch vụ đến khách hàng + chốt sale
- Thời gian làm việc: 9h sáng – 6h chiều
- Công ty ở Nguyễn Kiệm – Phú Nhuận – TPHCM

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thu nhập: Lương cơ bản + Hoa hồng sale gói dịch vụ + Hoa hồng theo KPI + Thưởng
- Thu nhập trung bình từ 12.000.000đ – 15.000.000đ
- Chế độ hợp đồng + Bảo hiểm đầy đủ', N'YÊU CẦU ỨNG VIÊN:
- Có kinh nghiệm về sale/chăm sóc khách hàng/ marketing/ telesale
- Ưu tiên các bạn có kiến thức trong các lĩnh vực chăm sóc sức khoẻ.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_246, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #247: Nhân viên kinh doanh (Công ty GETJOB & TECHSEED)
DECLARE @CId_247 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty GETJOB & TECHSEED');
IF @CId_247 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên kinh doanh' AND CompanyID = @CId_247)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên kinh doanh', N'MÔ TẢ CÔNG VIỆC:
- Yêu thích công nghệ và sản xuất điện ảnh, truyền hình
- Tư vấn, giới thiệu đến các khách hàng sử dụng các sản phẩm, dịch vụ của công ty
- Tìm kiếm, khai thác mở rộng mạng lưới đại lý
- Teamwork cùng các thành viên khác
- Trung thực, chịu khó học hỏi và có tinh thần cầu tiến.
- Hoàn thành KPIs cá nhân theo mỗi tuần/tháng/quý/năm.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Mức lương: 10 -15 triệu
- Làm việc trong môi trường năng động, thân thiện, có cơ hội sáng tạo, thể hiện năng lực.
- Thời gian làm việc: 8:30 đến 17:30 từ thứ 2 - thứ 6
- Địa điểm làm việc: Thạch Thị Thanh, Quận 1, TP.HCM', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp cao đẳng trở lên chuyên ngành, QTKD, Marketing, Truyền thông, Báo chí hoặc tương đương;
- Tiếng Anh cơ bản
- Cẩn thận và có trách nhiệm trong công việc;
- Hòa đồng, thân thiện với đồng nghiệp;
- Có khả năng chịu được áp lực, nhiệt tình sáng tạo trong công việc, làm việc độc lập, làm việc nhóm', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_247, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #248: Content Marketing (Công ty Lạc Việt)
DECLARE @CId_248 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Lạc Việt');
IF @CId_248 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Content Marketing' AND CompanyID = @CId_248)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Content Marketing', N'MÔ TẢ CÔNG VIỆC:
- Sáng tạo nội dung trên các kênh Digital của công ty (website, site 2.0, social,…)
- Phối hợp thực hiện sáng tạo nội dung cho các chiến dịch SEO, quảng cáo, PR truyền thông
- Hỗ trợ giải quyết các công việc liên quan đến marketing cùng team
- Đi backlink và seeding các từ khóa/bài viết trên website và web vệ tinh
- Thực hiện các chiến dịch SEO cùng team
- Hỗ trợ giải quyết các công việc liên quan đến marketing cùng team

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Có phụ cấp
- Hỗ trợ dấu mộc và chứng nhận thực tập
- Làm việc linh động, có thể thực tập từ xa
- Được học hỏi và bổ sung kiến thức, kinh nghiệm làm việc thực tế
- Hoàn toàn chủ động trong công việc
- SEO
- Có phụ cấp
- Hỗ trợ dấu mộc và chứng nhận thực tập
- Làm việc linh động, có thể thực tập từ xa
- Được học hỏi và bổ sung kiến thức, kinh nghiệm làm việc thực tế
- Hoàn toàn chủ động trong công việc', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 3-4 chuyên ngành báo chí/truyền thông/marketing,…
- Có năng khiếu và đam mê viết lách (có bài kiểm tra nhỏ trước khi tuyển dụng)
- Có kinh nghiệm viết content là một điểm cộng
- Nhiệt tình, chăm chỉ, cầu tiến, ham học hỏi, có trách nhiệm với công việc
- Thời gian thực tập 4h/ngày – 5 ngày/tuần (thực tập 3 tháng)
- Có laptop cá nhân
- Sinh viên năm 3-4 chuyên ngành báo chí/truyền thông/marketing/công nghệ thông tin,…
- Có hiểu viết về SEO và công cụ tìm kiếm Google (có bài kiểm tra nhỏ trước khi tuyển dụng)
- Kiên nhẫn và chịu khó, có trách nhiệm với công việc
- Thời gian thực tập 4h/ngày – 5 ngày/tuần (thực tập 3 tháng)
- Có laptop cá nhân', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_248, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #249: WEB DEVELOPER (Công ty Lạc Việt)
DECLARE @CId_249 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Lạc Việt');
IF @CId_249 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'WEB DEVELOPER' AND CompanyID = @CId_249)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'WEB DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Làm việc cùng các thành viên trong Nhóm Phát triển Phần mềm, có trách nhiệm phát triển các sản phẩm phần mềm trên nền ứng dụng web dựa trên yêu cầu của sản phẩm và kiến trúc của giải pháp, sử dụng công nghệ ASP.NET/.Net C#, .Net/C++.
- Thiết kế & viết code ứng dụng Web Application.
- Nghiên cứu và ứng dụng các công nghệ mới.
- Review và cải tiến code đã được giao', N'YÊU CẦU ỨNG VIÊN:
- Đã tốt nghiệp hoặc sinh viên năm cuối đại học chuyên ngành CNTT (phần mềm).
- Có kiến thức chung về một trong các ngôn ngữ lập trình như C/C#/.Net MVC/ASP.Net 2.0/HTML5/CSS3/Ajax/JQuery.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_249, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #250: Nhân viên QC (Công ty Lạc Việt)
DECLARE @CId_250 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Lạc Việt');
IF @CId_250 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Nhân viên QC' AND CompanyID = @CId_250)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Nhân viên QC', N'MÔ TẢ CÔNG VIỆC:
- Xây dựng các kế hoạch thử nghiệm cho các đề án phát triển phần mềm.
- Thiết kế test case cho việc thử nghiệm hệ thống và thử nghiệm chấp nhận
- Thực thi việc thử nghiệm dựa trên các tình huống thử nghiệm/ thủ tục thử nghiệm.
- Ghi nhận, báo cáo, thẩm tra và kiểm soát quá trình thử nghiệm.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được hỗ trợ chi phí trong thời gian thực tập, được join vào đội ngũ kỹ thuật làm dự án thực tế.
- Hết thời gian thực tập nếu đạt kết quả sẽ ký HĐ chính thức
- Đo lường, phân tích và báo cáo các dữ liệu thử nghiệm nhằm đánh giá chất lượng của sản phẩm.
- Đính kèm:', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp ĐH/CĐ chuyên ngành công nghệ thông tin, hệ thống thông tin kinh tế
- Ưu tiên có chứng nhận hoặc đã tham gia các khóa học về Kiểm Thử Phần Mềm
- Kỹ năng vận dụng các kỹ thuật thử nghiệm trong việc thiết kế test case.
- Kỹ năng sử dụng các công cụ thử nghiệm tự động hay công cụ quản lý thử nghiệm.
- Đọc hiểu và giao tiếp tiếng Anh: khá
- Quan tâm đến chi tiết, sự chính xác.
- Tích cực, chủ động, nhiệt tình trong công việc.
- Có tinh thần trách nhiệm
- Làm việc theo đội, nhóm
- Tinh thần hợp tác', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_250, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #251: FRONT – END (REACTNATIVE, REACTJS,… ) (Công ty FPT Software HCM)
DECLARE @CId_251 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT Software HCM');
IF @CId_251 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'FRONT – END (REACTNATIVE, REACTJS,… )' AND CompanyID = @CId_251)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'FRONT – END (REACTNATIVE, REACTJS,… )', N'MÔ TẢ CÔNG VIỆC:
- Tham gia chương trình “Đào tạo tân binh” chuyên sâu trong vòng 3-4 tháng về Front-End để chuẩn bị các kiến thức và hoàn thiện kỹ năng trước khi tham gia làm việc tại các dự án lớn của FPT Software.
- Được đào tạo về quy trình phát triển dự án phần mềm chuyên nghiệp theo các tiêu chuẩn quốc tế. Luyện tập kỹ năng coding trong dự án với các chuyên gia công nghệ & lập trình viên nhiều năm kinh nghiệm.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được nhận học bổng đào tạo lên đến 250% học phí (tương đương trợ cấp đào tạo toàn khóa học lên đến 20.000.000VND/khóa) tùy theo mức độ đóng góp và kết quả đào tạo.
- Sau khi kết thúc đào tạo tại FSOFT Academy: Tham gia làm việc tại các dự án với mức thu nhập hấp dẫn tương xứng với kỹ năng và kinh nghiệm của bạn, trung bình từ 8.000.000 VNĐ - 15.000.000 VNĐ/tháng. Thu nhập trung bình 1 năm từ 13-18 tháng lương, tùy theo kết quả đào tạo và làm việc. Được đào tạo thêm các kiến thức về các công nghệ mới như: Cloud (AWS/ Azure…), DevOps; Frontend (Angular/ ReactJS…); Hưởng các chính sách như: Hỗ trợ thi các chứng chỉ chuyên nghiệp quốc tế,hỗ trợ mua nhà, bảo hiểm FPT care – chăm sóc sức khỏe toàn diện…
- Cơ hội phát triển bản thân và làm việc cùng các chuyên gia giỏi nhất của FPT Software và khách hàng lớn đến từ Mỹ, Pháp, Singapore, Nhật Bản…', N'YÊU CẦU ỨNG VIÊN:
- Tiếng Anh giao tiếp căn bản
- Tư duy lập trình tốt, nắm vững kiến thức lập trình và mong muốn học hỏi chuyên sâu về Front-End.
- Có thể tham gia đào tạo/làm việc Full-time từ thứ 2 - thứ 6.
- Ham học hỏi, máu lửa, nhiệt huyết, sẵn sàng chinh chiến đối đầu với thử thách khó khăn tại các dự án phần mềm lớn. Tuân thủ kỷ luật & có trách nhiệm với công việc.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_251, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #252: BACK – END (JAVA, .NET, AUTOMATION TESTING, DEVOPS, … ) (Công ty FPT Software HCM)
DECLARE @CId_252 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty FPT Software HCM');
IF @CId_252 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'BACK – END (JAVA, .NET, AUTOMATION TESTING, DEVOPS, … )' AND CompanyID = @CId_252)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'BACK – END (JAVA, .NET, AUTOMATION TESTING, DEVOPS, … )', N'MÔ TẢ CÔNG VIỆC:
- Tham gia chương trình “Đào tạo tân binh” chuyên sâu trong vòng 3-4 tháng về Back-End để chuẩn bị các kiến thức và hoàn thiện kỹ năng trước khi tham gia làm việc tại các dự án lớn của FPT Software.
- Được đào tạo về quy trình phát triển dự án phần mềm chuyên nghiệp theo các tiêu chuẩn quốc tế. Luyện tập kỹ năng coding trong dự án với các chuyên gia công nghệ & lập trình viên nhiều năm kinh nghiệm.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Được nhận học bổng đào tạo lên đến 250% học phí (tương đương trợ cấp đào tạo toàn khóa học lên đến 20.000.000VND/khóa) tùy theo mức độ đóng góp và kết quả đào tạo.
- Sau khi kết thúc đào tạo tại FSOFT Academy: Tham gia làm việc tại các dự án với mức thu nhập hấp dẫn tương xứng với kỹ năng và kinh nghiệm của bạn, trung bình từ 8.000.000 VNĐ - 15.000.000 VNĐ/tháng. Thu nhập trung bình 1 năm từ 13-18 tháng lương, tùy theo kết quả đào tạo và làm việc. Được đào tạo thêm các kiến thức về các công nghệ mới như: Cloud (AWS/ Azure…), DevOps; Frontend (Angular/ ReactJS…); Hưởng các chính sách như: Hỗ trợ thi các chứng chỉ chuyên nghiệp quốc tế,hỗ trợ mua nhà, bảo hiểm FPT care – chăm sóc sức khỏe toàn diện…
- Cơ hội phát triển bản thân và làm việc cùng các chuyên gia giỏi nhất của FPT Software và khách hàng lớn đến từ Mỹ, Pháp, Singapore, Nhật Bản…
- Có thể tham gia đào tạo/làm việc Full-time từ thứ 2 - thứ 6.
- Ham học hỏi, máu lửa, nhiệt huyết, sẵn sàng chinh chiến đối đầu với thử thách khó khăn tại các dự án phần mềm lớn. Tuân thủ kỷ luật & có trách nhiệm với công việc.
- Liên hệ Bộ phận Tuyển dụng', N'YÊU CẦU ỨNG VIÊN:
- Tiếng Anh giao tiếp căn bản
- Tư duy lập trình tốt, nắm vững kiến thức lập trình và mong muốn học hỏi chuyên sâu về Front-End.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_252, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #253: LẬP TRÌNH VIÊN (Công ty BITTO SOLUTION)
DECLARE @CId_253 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty BITTO SOLUTION');
IF @CId_253 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'LẬP TRÌNH VIÊN' AND CompanyID = @CId_253)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'LẬP TRÌNH VIÊN', N'MÔ TẢ CÔNG VIỆC:
- Tham gia làm việc tại các dự án phần mềm cho các quốc gia Úc, Nhật, Việt Nam.
- Thực hiện các công việc được giao của trưởng nhóm.
- Sửa chữa, khắc phục các lỗi lập trình.', N'YÊU CẦU ỨNG VIÊN:
- Yêu cầu bắt buộc
- Có kinh nghiệm về một trong số các ngôn ngữ lập trình: React Js, Vue Js, Node Js, Java/Java Script, React native, PHP, Python, .Net.
- Có tính kỷ luật cao và trách nhiệm trong công việc.
- Có khả năng làm việc nhóm và giao tiếp tốt.
- Ưu tiên
- Nắm bắt nhanh xu hướng công nghệ mới.
- Có khả năng giao tiếp thành thạo Tiếng Anh hoặc Tiếng Nhật.
- Quyền lợi và chế độ:
- Có cơ hội onsite ở văn phòng tại Nhật, Úc.
- Cơ hội làm việc trong các dự án quốc tế lớn với các chuyên gia hàng đầu trong lĩnh vực công nghệ thông tin.
- Mức lương, thưởng
- Mức hấp dẫn cạnh tranh với thị trường.
- Thưởng tháng lương thứ 13.
- Được hưởng BHXH, BHYT, BHTN theo chế độ nhà nước ban hành.
- Được hưởng 15 ngày phép mỗi năm
- Thời gian làm việc
- Giờ làm việc: Từ 8h00 đến 17h00
- Ngày làm việc: Từ thứ 2 đến thứ 6', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_253, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #254: NHÂN VIÊN FRONT END (Tin)
DECLARE @CId_254 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Tin');
IF @CId_254 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN FRONT END' AND CompanyID = @CId_254)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN FRONT END', N'MÔ TẢ CÔNG VIỆC:
- Cắt layout website từ file thiết kế sang dạng HTML
- Tương tác API với hệ thống back-end được cung cấp

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc linh hoạt, chủ động (Có thể bắt đầu làm việc từ 9h hoặc 10h).
- Môi trường làm việc trẻ trung, năng động (phần lớn đều trong độ tuổi 9x), được mở nhạc trong phòng làm việc.
- Thường xuyên làm việc với khách hàng/đối tác nước ngoài, có cơ hội công tác nước ngoài.
- Các sáng kiến đem lại nguồn lợi cho công ty sẽ được thưởng nóng & đầu tư Start up
- Du lịch hàng năm
- Hưởng đầy đủ chế độ BHXH,BHYT, BHTN, Công đoàn, mừng sinh nhật, thưởng lương tháng 13 và thưởng Tết.', N'YÊU CẦU ỨNG VIÊN:
- Thành thạo ReactJS/Bootstrap/HTML5/CSS/JS.
- Quen thuộc với việc kiểm thử trình duyệt và debugging
- Nắm rõ toàn bộ quá trình phát triển web (thiết kế, phát triển và thực thi)
- Sử dụng được Photoshop để cắt layout
- Khả năng tự nghiên cứu tài liệu, công nghệ mới
- Có kiến thức responsive. (Có kinh nghiệm trong thiết kế đồ họa website là một lợi thế)', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_254, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #255: NHÂN VIÊN LẬP TRÌNH AI (Tin)
DECLARE @CId_255 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Tin');
IF @CId_255 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN LẬP TRÌNH AI' AND CompanyID = @CId_255)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN LẬP TRÌNH AI', N'MÔ TẢ CÔNG VIỆC:
- Phân tích và khai thác dữ liệu từ các dataset
- Xây dựng thuật toán triển khai các hệ thống AI

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc linh hoạt, chủ động (Có thể bắt đầu làm việc từ 9h hoặc 10h).
- Môi trường làm việc trẻ trung, năng động (phần lớn đều trong độ tuổi 9x), được mở nhạc trong phòng làm việc.
- Thường xuyên làm việc với khách hàng/đối tác nước ngoài, có cơ hội công tác nước ngoài.
- Các sáng kiến đem lại nguồn lợi cho công ty sẽ được thưởng nóng & đầu tư Startup
- Du lịch hàng năm
- Hưởng đầy đủ chế độ BHXH,BHYT, BHTN, Công đoàn, mừng sinh nhật, thưởng lương tháng 13 và thưởng Tết.', N'YÊU CẦU ỨNG VIÊN:
- Thành thạo ngôn ngữ lập trình python.
- Thành thạo hệ quản trị cơ sở dữ liệu SQL như Mysql, mariadb, MS Sql
- Hiểu về Restful là 1 lợi thế
- Hiểu về 1 trong những framework tensorflow,pytorch,Mxnet... là 1 lợi thế
- Khả năng tự nghiên cứu tài liệu, công nghệ mới', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_255, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #256: NHÂN VIÊN LẬP TRÌNH GAME (Tin)
DECLARE @CId_256 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Tin');
IF @CId_256 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN LẬP TRÌNH GAME' AND CompanyID = @CId_256)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN LẬP TRÌNH GAME', N'MÔ TẢ CÔNG VIỆC:
- Phát triển các dự án game 2D/3D.
- Phát triển các thư viện, plugin...phục vụ công việc chung.
- Phát triển các dự án game tương tác trong lĩnh vực giải trí, truyền thông .
- Thực hiện các nhiệm vụ phát triển game theo yêu cầu của quản lý.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc linh hoạt, chủ động (Có thể đi làm từ 9 hoặc 10h).
- Môi trường làm việc trẻ trung (phần lớn đều sinh từ 1990 trở về sau), nhạc luôn được mở trong giờ làm việc.
- Thường xuyên làm việc với khách hàng/ đối tác nước ngoài, có cơ hội công tác nước ngoài.
- Các sáng kiến đem lại nguồn lợi cho công ty sẽ được thưởng nóng
- Du lịch hàng năm (Trong và ngoài nước)
- Hưởng đầy đủ chế độ BHXH, BHYT, BHTN, Công đoàn, mừng sinh nhật, thưởng lương tháng 13 và thưởng Tết.', N'YÊU CẦU ỨNG VIÊN:
- Yêu thích lập trình và làm game.
- Đã từng làm game là một lợi thế.
- Biết sử dụng C# hoặc Python, có kiến thức thức tốt về hướng đối tượng .
- Có kiến thức tốt về thuật toán, cấu trúc dữ liệu và lập trình hướng đối tượng .
- Có tinh thần tự giác, làm việc độc lập cũng như không ngại việc hỗ trợ đồng nghiệp.
- Có trách nhiệm với sản phẩm, cải thiện hiệu năng, hiệu ứng cho sản phẩm.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_256, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #257: NHÂN VIÊN LẬP TRÌNH MOBILE DEVELOPER (REACT NATIVE) (Tin)
DECLARE @CId_257 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Tin');
IF @CId_257 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN LẬP TRÌNH MOBILE DEVELOPER (REACT NATIVE)' AND CompanyID = @CId_257)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN LẬP TRÌNH MOBILE DEVELOPER (REACT NATIVE)', N'MÔ TẢ CÔNG VIỆC:
- Xây dựng mobile app cross-platform trên React Native framework
- Tương tác làm việc với các team khác (Design, Backend API...) để phát triển các tính năng của ứng dụng.
- Tìm hiểu các công nghệ mới, giúp nâng cao hiệu suất, khả năng mở rộng ứng dụng.
- Hỗ trợ các dự án liên quan khác theo yêu cầu công việc.', N'YÊU CẦU ỨNG VIÊN:
- Nắm vững kiến thức để phát triển ứng dụng mobile sử dụng công nghệ React Native.
- Thành thạo HTML5/CSS3/Javascript.
- Có kiến thức về RESTful APIs.
- Có kinh nghiệm sử dụng git như GitHub/GitLab ...
- Có sản phẩm React Native đang chạy thực tế, có kiến thức về ReactJS và kiến trúc Redux là một lợi thế.
- Có kinh nghiệm chuyên phát triển trên Android hoặc iOS là một lợi thế.
- Tiếng Anh đọc hiểu tài liệu kỹ thuật, có thể giao tiếp là một lợi thế
- Năng động, sáng tạo, nhiệt tình trong công việc.
- Quyền lợi:
- Thời gian làm việc linh hoạt, chủ động (Có thể bắt đầu làm việc từ 9h hoặc 10h).
- Môi trường làm việc trẻ trung, năng động (phần lớn đều trong độ tuổi 9x), được mở nhạc trong phòng làm việc.
- Thường xuyên làm việc với khách hàng/đối tác nước ngoài, có cơ hội công tác nước ngoài.
- Các sáng kiến đem lại nguồn lợi cho công ty sẽ được thưởng nóng & đầu tư Start up
- Du lịch hàng năm
- Hưởng đầy đủ chế độ BHXH,BHYT, BHTN, Công đoàn, mừng sinh nhật, thưởng lương tháng 13 và thưởng Tết.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_257, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #258: NHÂN VIÊN LẬP TRÌNH PHP (Tin)
DECLARE @CId_258 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Tin');
IF @CId_258 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN LẬP TRÌNH PHP' AND CompanyID = @CId_258)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN LẬP TRÌNH PHP', N'MÔ TẢ CÔNG VIỆC:
- Phát triển các dự án trên nền tảng wordpress cho công ty và đối tác.
- Tham gia phát triển các ứng dụng, nâng cấp và triển khai các sản phẩm phần mềm theo xu hướng công nghệ trên nền tảng PHP.
- Tìm hiểu yêu cầu, phân tích, thiết kế, nghiên cứu công nghệ công nghệ mới và review source code, đưa ra giải pháp áp dụng vào sản phẩm dịch vụ của công ty

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc linh hoạt, chủ động (Có thể bắt đầu làm việc từ 9h hoặc 10h).
- Môi trường làm việc trẻ trung, năng động (phần lớn đều trong độ tuổi 9x), được mở nhạc trong phòng làm việc.
- Thường xuyên làm việc với khách hàng/đối tác nước ngoài, có cơ hội công tác nước ngoài.
- Các sáng kiến đem lại nguồn lợi cho công ty sẽ được thưởng nóng & đầu tư Start up
- Du lịch hàng năm
- Hưởng đầy đủ chế độ BHXH,BHYT, BHTN, Công đoàn, mừng sinh nhật, thưởng lương tháng 13 và thưởng Tết.', N'YÊU CẦU ỨNG VIÊN:
- Biết Wordpress là một lợi thế
- Thành thạo PHP, MYSQL, Bootstrap, HTML5, CSS, JS.
- Có khả năng làm việc với các phần mềm đồ họa (AI, Photoshop)
- Có kiến thức về Web responsive
- Có thể viết Module, Plugin tùy biến
- Nắm rõ được quá trình phát triển web (thiết kế, phát triển, thực thi)
- Có khả năng debug, optimize source code
- Có khả năng làm việc nhóm hoặc độc lập tốt
- Có khả năng đọc hiểu và maintain các dự án cũ
- Hiểu biết về SEO là một lợi thế', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_258, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #259: WORDPRESS (Tin)
DECLARE @CId_259 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Tin');
IF @CId_259 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'WORDPRESS' AND CompanyID = @CId_259)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'WORDPRESS', N'MÔ TẢ CÔNG VIỆC:
- Phát triển các dự án trên nền tảng wordpress cho công ty và đối tác.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Sẽ được hướng dẫn kiến thức mới trong quá trình làm việc.
- Được training kỹ năng mềm và kinh nghiệm làm việc.
- Được tiếp xúc với nhiều công nghệ mới nhất.
- Khuyến khích tự học, chứng minh năng lực lên skill-set sẽ được tăng lương.
- 6 tháng review lương 1 lần (tăng lương hoặc không tuỳ vào năng lực của bạn)
- Môi trường làm việc:
- Vui vẻ, năng động, đầy đủ tiện nghi (phòng ăn, GYM, phòng game giải trí với Play Station, Xbox, v.v...)
- Được du lịch mỗi năm (trong hoặc ngoài nước)
- Được tham gia các hoạt động giải trí: BBQ cả ngày, các cuộc thi đá banh, các cuộc thi “Bánh bèo”, v.v...với nhiều phần thưởng có giá trị hiện kim hấp dẫn.
- Được công ty tổ chức sinh nhật và tặng quà, hoặc được mời ăn sinh nhật 12 lần trong năm.
- Được trang bị máy móc hiện đại trong quá trình làm việc.
- Được hưởng đầy đủ các quyền lợi Bảo hiểm, lương tháng 13 theo pháp luật Việt Nam.
- Liên hệ Bộ phận Tuyển dụng
- Địa chỉ làm việc: 86/33 Âu Cơ, Phường 9, Quận Tân Bình, TP. HCM
- Tiêu đề thư ghi theo cú pháp: CV_CHÍNH THỨC / THỰC TẬP_VỊ TRÍ_ HỌ VÀ TÊN
- Đính kèm:', N'YÊU CẦU ỨNG VIÊN:
- Có kinh nghiệm làm việc với Wordpress từ 1 năm trở lên.
- Thành thạo PHP, MYSQL, Bootstrap, HTML5, CSS, JS.
- Có khả năng làm việc với các phần mềm đồ họa (AI, Photoshop)
- Có kiến thức về Web responsive
- Có thể viết Module, Plugin tùy biến
- Nắm rõ được quá trình phát triển web (thiết kế, phát triển, thực thi)
- Có khả năng debug, optimize source code
- Có khả năng làm việc nhóm hoặc độc lập tốt
- Có khả năng đọc hiểu và maintain các dự án cũ
- Hiểu biết về SEO là một lợi thế', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_259, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #260: JAVA DEVELOPER (FRESHER/ INTERN) (Công ty TPS Software)
DECLARE @CId_260 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TPS Software');
IF @CId_260 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'JAVA DEVELOPER (FRESHER/ INTERN)' AND CompanyID = @CId_260)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'JAVA DEVELOPER (FRESHER/ INTERN)', N'MÔ TẢ CÔNG VIỆC:
- TPS Software is looking for Fresher/ Intern Java Developer to be a part of our proactive and energetic team to build and develop, maintain the special products in Fintech, Telecom, etc. Your key responsibilities are:
- Participate in all phases of the development life-cycle;
- Develop well designed, efficient source code, conduct unit test and automation test as well;
- Perform bugs fixing, maintaining, enhancement of existing web modules;
- Involve in team’s discussion to find solutions for new requirements;', N'YÊU CẦU ỨNG VIÊN:
- Strong knowledge in Java development, especially Java Core and J2EE technologies (Servlets, JSPs or JSF);', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_260, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #261: JAVASCRIPT DEVELOPER (FRESHER/ INTERN) (Công ty TPS Software)
DECLARE @CId_261 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TPS Software');
IF @CId_261 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'JAVASCRIPT DEVELOPER (FRESHER/ INTERN)' AND CompanyID = @CId_261)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'JAVASCRIPT DEVELOPER (FRESHER/ INTERN)', N'MÔ TẢ CÔNG VIỆC:
- We are looking for Fresher/ Intern JavaScript Developer to join our amazing team for new projects. Your main tasks will involve in development of front end, server-side logic, definition and maintenance of the central database, and ensuring high performance and responsiveness to requests from the client.
- Your responsibility will be:
- Contribute in all phases of software development life cycle;
- Write well designed, testable, efficient source code;
- Ensure the best possible performance, quality and responsiveness of the applications;
- Support continuous improvement by investigating alternatives and technologies and presenting these for architectural review;', N'YÊU CẦU ỨNG VIÊN:
- Bachelor’s degree in Computer Science, Software Engineering, Mathematics, or a related field of study;
- Fresher in software development with good technical background and communication skills are welcome;
- Object Oriented analysis and design using common data structures, algorithms,
- design patterns;
- Extensive knowledge of VueJS or other frontend frameworks (ReactJS, AngularJS);', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_261, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #262: .NET DEVELOPER (FRESHER/ INTERN) (Công ty TPS Software)
DECLARE @CId_262 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TPS Software');
IF @CId_262 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'.NET DEVELOPER (FRESHER/ INTERN)' AND CompanyID = @CId_262)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'.NET DEVELOPER (FRESHER/ INTERN)', N'MÔ TẢ CÔNG VIỆC:
- We are looking for Fresher/ Intern .NET Developer to work as part of an established and collaborative Agile/ Scrum development team to build and develop the special.
- Your key responsibilities are:
- Receive tasks from the Project Manager;
- Develop new features and enhancements for both frontend and backend site;
- Clarify questions with customer via Jira, Slack and conference;', N'YÊU CẦU ỨNG VIÊN:
- Strong knowledge in OOP (C#/ ASP.NET MVC / .NET Core preferred) as well as database knowledge (SQL Server preferred), Design Patterns;
- Good knowledge with one of front-end framework below Angular JS, VUE JS, React JS;
- Knowledge with responsive design using bootstrap;', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_262, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #263: CỘNG TÁC VIÊN TRIỂN KHAI DỰ ÁN PHẦN MỀM (Công ty HQ SOFT)
DECLARE @CId_263 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty HQ SOFT');
IF @CId_263 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CỘNG TÁC VIÊN TRIỂN KHAI DỰ ÁN PHẦN MỀM' AND CompanyID = @CId_263)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CỘNG TÁC VIÊN TRIỂN KHAI DỰ ÁN PHẦN MỀM', N'MÔ TẢ CÔNG VIỆC:
- Hướng dẫn khách hàng sử dụng phần mềm tại văn phòng của khách hàng ở các tỉnh thành trên toàn quốc.
- Hỗ trợ khách hàng trong suốt quá trình thực hiện dự án.
- Chuẩn bị các tài liệu phục vụ dự án: Tài liệu đào tạo, hướng dẫn sử dụng.
- Chuẩn bị dữ liệu của khách hàng và đưa vào hệ thống.
- Đảm bảo và chịu trách nhiệm về chất lượng, thời gian hoàn thành triển khai tại mỗi nơi được phân công.
- Báo cáo công việc hàng ngày cho trưởng nhóm.
- Số lượng: 12 Nam/Nữ
- Lương 7-8 triệu/tháng', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc đã tốt nghiệp CĐ/ĐH trở lên – có Chuyên ngành về CNTT, Tài Chính Kế Toán.
- Không yêu cầu kinh nghiệm.
- Kỹ năng giao tiếp tốt.
- Có khả năng chịu áp lực công việc.
- Có khả năng đi công tác dài hạn ở tỉnh.
- Có tinh thần trách nhiệm cao.
- PHÚC LỢI TẠI HQSOFT:
- Lương và công tác phí.
- Cơ hội trở thành nhân viên chính thức sau khi kết thúc dự án.
- Cơ hội huấn luyện, đào tạo chuyên môn nâng cao nghiệp vụ và kỹ thuật.
- Đồng nghiệp, môi trường làm việc hiện đại, năng động, thân thiện và cởi mở.
- Thời gian làm việc: 8.00 AM – 17.30 PM, Thứ 2 – Thứ 6, Nghỉ hàng tuần Thứ 7 & Chủ nhật. Đi công tác theo lịch khách hàng hoặc kế hoạch của dự án.
- Liên hệ Bộ phận Tuyển dụng
- Tên đơn vị: Công ty TNHH HQSOFT
- Người đại diện : Trần Thị Dung', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_263, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #264: BUSINESS ANALYST INTERN (Công ty CITY NOW)
DECLARE @CId_264 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty CITY NOW');
IF @CId_264 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'BUSINESS ANALYST INTERN' AND CompanyID = @CId_264)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'BUSINESS ANALYST INTERN', N'MÔ TẢ CÔNG VIỆC:
- Làm việc với những dự án, sản phẩm công nghệ của Citynow và khách hàng.
- Phân tích giải pháp, nắm rõ các yêu cầu về hệ thống, tính năng của sản phẩm.
- Tìm hiểu, nghiên cứu và so sánh về các dự án và sản phẩm của các công ty cùng lĩnh vực,
- đưa ra những sáng kiến và đánh giá phù hợp cho những sản phẩm và dự án của công ty.
- Đồng thời, đưa ra những kế hoạch nhằm phát huy lợi thế và cải tiến sản phẩm và dự án.
- Báo cáo thường xuyên về kết quả làm việc với nhóm và cấp trên.
- Quản lý chất lượng sản phẩm đạt đúng yêu cầu đề ra.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Trợ cấp thực tập 2.000.000 đ/tháng, cơ hội trở thành TALENT FRESHER với trợ cấp thực
- tập 8.000.000 đ/tháng
- Được training tận tình, hướng dẫn làm báo cáo và ký giấy thực tập.
- Môi trường làm việc trẻ trung, năng động, thân thiện.
- Được tìm hiểu và làm việc trong môi trường công ty công nghệ.
- Cơ hội làm việc và giao lưu học hỏi với các khách hàng, đối tác người Nhật.
- Có cơ hội được trở thành nhân viên chính thức.
- Các hoạt động team building, du lịch hằng năm, các sự kiện và sinh nhật theo tháng.
- Công ty thường xuyên tổ chức các seminar do chính nhân viên công ty thực hiện, tạo điều
- kiện cho nhân viên nghiên cứu, trao đổi, phát triển.', N'YÊU CẦU ỨNG VIÊN:
- Đang theo học khối ngành kinh tế và yêu thích làm việc với công nghệ.
- Có đam mê và định hướng làm việc, phát triển các sản phẩm công nghệ phần mềm.
- Có kỹ năng logic, phân tích và lập kế hoạch.
- Có kỹ năng giải quyết vấn đề và quản lý thời gian hiệu quả.
- Có tinh thần trách nhiệm và ham học hỏi.
- Chủ động trong công việc.
- Có kỹ năng giao tiếp, truyền đạt tốt và kết nối team.
- Tiếng Anh căn bản.
- Có thể đi thực tập tối thiểu 4 ngày/tuần.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_264, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #265: ​COMPUTER HARDWARE INTERN (Công ty CITY NOW)
DECLARE @CId_265 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty CITY NOW');
IF @CId_265 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'​COMPUTER HARDWARE INTERN' AND CompanyID = @CId_265)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'​COMPUTER HARDWARE INTERN', N'MÔ TẢ CÔNG VIỆC:
- Tham gia thảo luận, phát triển ý tưởng, làm việc cùng team hardware nhằm phát triển sản
- phẩm của công ty
- Làm việc trên hệ thống trải rộng từ hardware, firmware, software, network và mobile app
- Tìm hiểu cách vận hành của một số thiết bị, cấu hình cho thiết bị hoạt động dưới sự hướng
- dẫn của cấp trên.
- Kết nối các thiết bị ngoại vi với một hệ thống nhúng nhỏ và cấu hình để hoạt động.
- Viết chương trình cho các thiết bị, vận hành và kiểm thử thiết bị hoạt động
- Các công việc khác theo sự phân công từ cấp trên.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Trợ cấp thực tập hấp dẫn, hỗ trợ toàn bộ chi phí gửi xe
- Cơ hội gia nhập đội ngũ nhân viên chính thức
- Môi trường làm việc năng động, thân thiện.
- Được hướng dẫn tận tình, tạo nhiều cơ hội phát tiển, thăng tiến trong công việc.
- Trợ cấp phát triển nghề nghiệp như tài liệu học tập, tham dự sự kiện hightech, học phí
- ngoại ngữ.
- Các hoạt động team building, du lịch hằng năm, các sự kiện, sinh nhật theo quý
- Công ty thường xuyên tổ chức các seminar do chính nhân viên công ty thực hiện, tạo điều kiện nghiên cứu, trao đổi, phát triển.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên Kỹ thuật máy tính hoặc điện điện tử có đam mê với các sản phẩm, thiết bị phần
- cứng
- Có các kiến thức cơ bản về hệ điều hành, mạng máy tính, lập trình nhúng.
- Có kiến thức về lập trình, biết ít nhất một loại ngôn ngữ lập trình.
- Có kiến thức về các chuẩn giao tiếp phần cứng,
- Tỉ mỉ, cẩn thận, kiên trì, chịu khó học hỏi. Có sức khỏe và khả năng sắp xếp là một lợi thế.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_265, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #266: NETWORK ENGINEER (Công ty KDDI)
DECLARE @CId_266 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty KDDI');
IF @CId_266 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NETWORK ENGINEER' AND CompanyID = @CId_266)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NETWORK ENGINEER', N'MÔ TẢ CÔNG VIỆC:
- Phụ trách việc khảo sát, thiết lập, kiểm tra và bảo trì đường truyền mạng của khách hàng
- Phụ trách kế hoạch kiểm tra L1/L2/L3 IP, tunnel, QOS và đáp ứng các tiêu chuẩn của hệ thống mạng KDDI
- Hỗ trợ kỹ thuật cho bộ phần Điều hành mạng và dịch vụ Cloud
- Giám sát tình trạng, chất lượng đường truyền mạng của khách hàng trên phạm vi toàn cầu
- Liên lạc, liên kết với các đối tác (nhà mạng trên toàn cầu) để xử lý sự cố mạng cho khách hàng
- Quản lý các đơn hàng của dịch vụ KDDI cung cấp trên toàn cầu như đường truyền Internet
- Phối hợp với các nhà mạng quốc tế để triển khai đơn hàng (giao tiếp bằng tiếng Anh)
- Theo dõi và báo cáo qui trình triển khai đơn hàng cho bộ phận Sales (giao tiếp bằng tiếng Nhật)
- Quản lý việc bảo trì mạng với các nhà mạng trên toàn cầu
- Tiếp nhận và kiểm tra các thông báo về việc bảo trì từ nhà mạng
- Báo cáo và xin tiếp nhận từ phía khách hàng nhằm thực hiện bảo trì', N'YÊU CẦU ỨNG VIÊN:
- Chuyên ngành Công nghệ thông tin, Mạng máy tính, Điện tử viễn thông
- Sinh viên năm cuối (Có thể làm việc toàn thời gian);
- Sử dụng tốt tiếng Anh (nghe, nói, đọc, viết)
- Thái độ làm việc tích cực, sẵn sàng học hỏi
- JAPANESE COORDINATOR
- Không phân biệt chuyên ngành
- Sử dụng tốt tiếng Anh và tiếng Nhật (trình độ N3)
- Thái độ làm việc tích cực, sẵn sàng học hỏi
- Tên đơn vị: CN CTY TNHH KDDI Việt Nam Tại KCVPM Quang Trung TP.HCM
- Người đại diện: SHIGETA HIROSHI
- Chức vụ: Giám đốc chi nhánh
- Địa chỉ: Tòa nhà QTSC Building 9, đường số 3, Công viên phần mềm Quang Trung, Phường Tân Chánh Hiệp, Quận 12, Thành Phố Hồ Chí Minh, Việt Nam.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_266, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #267: INTERN WEB APPLICATION TESTER (Công ty TO SOLUTIONS)
DECLARE @CId_267 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty TO SOLUTIONS');
IF @CId_267 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'INTERN WEB APPLICATION TESTER' AND CompanyID = @CId_267)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'INTERN WEB APPLICATION TESTER', N'MÔ TẢ CÔNG VIỆC:
- Nghe giải thích nghiệp vụ hệ thống từ leader của bộ phận đào tạo, dựa trên tài liệu thiết kế để test hệ thống, phát hiện lỗi, đảm bảo hệ thống chạy đúng với yêu cầu của bộ phận đào tạo;
- Báo cáo công việc trực tiếp cho Leader bộ phận đào tạo.
- Số lượng: 2

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Hỗ trợ chi phí đi lại, ăn uống trong thời gian thực tập;
- Có thể tham gia làm việc bán thời gian trong thời gian đi học hoặc trở thành nhân viên chính thức sau khi tốt nghiệp;
- Được tham gia các hoạt động xây dựng đội nhóm mỗi quý;
- Môi trường làm việc trẻ, năng động, tích cực;
- Môi trường thực hành tiếng nước ngoài, dễ dàng nâng cao khả năng ngoại ngữ, phát triển kỹ năng mềm cho bản thân.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối Đại Học/Cao Đẳng chuyên ngành CNTT;
- Có kiến thức về lập trình web ASP.net, các ngôn ngữ jQuery, CSS, HTML, C#, Database: SQLServer...;
- Chịu học hỏi, trách nhiệm, nhiệt tình, chủ động trong công việc;
- Có nguyện vọng gắn bó lâu dài với Công ty;
- Biết tiếng Nhật là một lợi thế.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_267, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #268: DEVELOPER (Công ty Xboss)
DECLARE @CId_268 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Xboss');
IF @CId_268 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'DEVELOPER' AND CompanyID = @CId_268)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Được đào tạo các kỹ năng để trở thành lập trình viên chuyên nghiệp.
- Được đào tạo về Python, Jquery, CSS,...
- Được đào tạo về nghiệp vụ, framework của phần mềm Odoo
- Hằng tuần lên công ty 1-2 ngày để nhận các yêu cầu hoặc các bài tập từ Leader, các ngày còn lại được phép ở nhà thực hiện các công việc được giao.
- Báo cáo hằng ngày tiến độ công việc đến Leader.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc đã tốt nghiệp các chuyên ngành về lập trình, phân tích dữ liệu…
- Hiểu và có khả năng phát triển ứng dụng phân tích hệ thống thông tin và phần mềm.
- Đã từng biết hoặc tìm hiểu về hệ thống ERP là một lợi thế
- Hiểu biết về Odoo ERP là một lợi thế.
- Nhanh nhẹn, có tư duy logic tốt, thích sáng tạo, thật thà và có trách nhiệm cao với công việc.
- Sẵn sàng học hỏi và có khả năng học hỏi nhanh các công nghệ.
- Có khả năng đọc hiểu tài liệu kỹ thuật bằng tiếng Anh', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_268, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #269: ​BUSINESS ANALYST (Công ty Xboss)
DECLARE @CId_269 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty Xboss');
IF @CId_269 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'​BUSINESS ANALYST' AND CompanyID = @CId_269)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'​BUSINESS ANALYST', N'MÔ TẢ CÔNG VIỆC:
- Được đào tạo về nghiệp vụ của vị trí Business Analyst - ERP
- Được đào tạo về Blueprint, QA, phân tích nghiệp vụ hệ thống, phát triển các đặc tả nghiệp vụ,...
- Hằng tuần lên công ty/online 1-2 ngày để nhận các yêu cầu hoặc các bài tập từ Leader, các ngày còn lại được phép ở nhà thực hiện các công việc được giao.
- Báo cáo hằng ngày tiến độ công việc đến Leader.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối hoặc đã tốt nghiệp các chuyên ngành về lập trình, phân tích dữ liệu…
- Hiểu và có khả năng phát triển ứng dụng phân tích hệ thống thông tin và phần mềm.
- Đã từng biết hoặc tìm hiểu về hệ thống ERP là một lợi thế
- Hiểu biết về Odoo ERP là một lợi thế.
- Nhanh nhẹn, có tư duy logic tốt, thích sáng tạo, thật thà và có trách nhiệm cao với công việc.
- Sẵn sàng học hỏi và có khả năng học hỏi nhanh các công nghệ.
- Có khả năng đọc hiểu tài liệu kỹ thuật bằng tiếng Anh
- Đính kèm:', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_269, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #270: Hình Thức: Nhân viên chính thức (Cmc Tssg)
DECLARE @CId_270 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Cmc Tssg');
IF @CId_270 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Hình Thức: Nhân viên chính thức' AND CompanyID = @CId_270)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Hình Thức: Nhân viên chính thức', N'MÔ TẢ CÔNG VIỆC:
- Cài đặt, cấu hình, năng cấp và bảo trì hệ thống quản trị cơ sở dữ liệu (Oracle Database, SQL Server, DB2)
- Theo dõi, xử lý và khắc phục sự cố liên quan đến hệ thống CSDL.
- Tối ưu hóa hệ thống CSDL.
- Sao lưu và phục hồi các hệ thống CSDL.
- Vận hành và quản trị các hệ thống CSDL.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Các chế độ phúc lợi: bảo hiểm y tế, bảo hiểm xã hội, bảo hiểm thất nghiệp,…
- Nghỉ hè, thưởng lễ tết, thành lập công ty/tập đoàn.
- Bảo hiểm sức khỏe cao cấp cho chính mình và thân nhân
- Tăng lương hàng năm.
- Được đào tạo nâng cao kỹ năng chuyên môn và kỹ năng mềm, phát triển nghề nghiệp và thăng tiến.
- Môi trường làm việc mở, năng động, thân thiện và luôn được giúp đỡ hoặc đưa ra ý kiến.
- Được cấp laptop.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Đại Học chuyên ngành CNTT hoặc Hệ thống thông tin.
- Có kiến thức về CSDL.
- Thành thạo T-SQL hoặc SQL, PL/SQL
- Có kiến thức cơ bản về hệ điều hành Windows, Linux
- Khả năng đọc hiểu và nói tiếng Anh lưu loát.
- Có kỹ năng giải quyết vấn đề', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_270, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #271: TESTER INTERN (Công ty CMC TSSG)
DECLARE @CId_271 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty CMC TSSG');
IF @CId_271 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'TESTER INTERN' AND CompanyID = @CId_271)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'TESTER INTERN', N'MÔ TẢ CÔNG VIỆC:
- Tham gia vào các giai đoạn phát triển phần mềm, phân tích thiết kế, kiểm thử.
- Tìm hiểu và hỗ trợ viết Test case
- Hỗ trợ hoàn thành các tài liệu đào tạo theo chức năng', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên đại học năm cuối chuyên ngành CNTT, ưu tiên các bạn có thể thực tập full time
- Kỹ năng làm việc nhóm, sáng tạo, nhiệt tình và có trách nhiệm trong công việc
- Sẵn sàng nghiên cứu công nghệ mới phục vụ cho dự án
- Kỹ năng làm việc nhóm, sáng tạo, nhiệt tình và có trách nhiệm trong công việc', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_271, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #272: DEVELOPER INTERN (Công ty CMC TSSG)
DECLARE @CId_272 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty CMC TSSG');
IF @CId_272 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'DEVELOPER INTERN' AND CompanyID = @CId_272)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'DEVELOPER INTERN', N'MÔ TẢ CÔNG VIỆC:
- Được đào tạo về chuyên môn & nghiệp vụ
- Tham gia thực hiện chức năng theo yêu cầu công việc
- Nghiên cứu công nghệ và phát triển sản phẩm', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên đại học năm cuối chuyên ngành CNTT, ưu tiên các bạn có thể thực tập full time
- Có kiến thức về kỹ thuật lập trình
- Kiến thức về phân tích & thiết kế cơ sở dữ liệu cơ bản
- Đã hoàn thành ít nhất một đồ án môn học (có demo và thực hiện bất kỳ bởi 1 ngôn ngữ lập trình)', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_272, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #273: WEBINAR INTERN (Công ty CMC TSSG)
DECLARE @CId_273 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty CMC TSSG');
IF @CId_273 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'WEBINAR INTERN' AND CompanyID = @CId_273)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'WEBINAR INTERN', N'MÔ TẢ CÔNG VIỆC:
- Triển khai sự kiện theo lịch phân công từ Team Leader
- Xử lý sự cố, cập nhật thông tin và đưa ra giải pháp, hướng xử lý nhanh gọn cho khách hàng
- Phân tích, phối hợp và giải quyết các nguyên nhân gốc rễ của vấn đề.
- Chủ động làm việc với các đội kinh doanh, về mặt kỹ thuật, để đưa ra các đề xuất và thuyết phục khách hàng hướng theo đáp ứng các các giải pháp, công nghệ mới nhất.
- Chủ động làm việc với Khách hàng, nhà cung cấp trong từng dự án
- Có thể tham gia các dự án đột xuất về đêm hoặc cuối tuần, trong tỉnh hoặc ngoại tỉnh.', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức CNTT căn bản hoặc tìm hiểu về 1 trong các hạng mục dưới đây
- Office: Word, Excel, Powerpoint
- Design: Adobe Photoshop, Adobe Illustrator, …
- Film maker: Adobe Premier, Active Presenter, …
- Livestream: OBS, Xsplit, vMix, Facebook, Youtube, Cisco Webex, Zoom, Adobe Connect, …
- Physical hardware: Camera IP, Camera digital, Mixer, soundcard, switch, router, …
- OS series: Windows, MacOS
- Các kỹ năng mềm: giao tiếp, làm việc nhóm, xử lý vấn đề, lập kế hoạch,
- Ưu tiên các ứng viên giỏi giao tiếp, nhanh nhẹn, nhiệt tình, chịu khó nắm bắt công việc, học hỏi công nghệ nhanh', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_273, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #274: NHÂN VIÊN KINH DOANH (Công ty CMC TSSG)
DECLARE @CId_274 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty CMC TSSG');
IF @CId_274 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN KINH DOANH' AND CompanyID = @CId_274)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN KINH DOANH', N'MÔ TẢ CÔNG VIỆC:
- Nghiên cứu tìm hiểu, nắm bắt các sản phẩm/giải pháp CNTT của công ty.
- Tạo lập quan hệ và chăm sóc khách hàng: Nghiên cứu, khai thác và phân tích thông tin khách hàng, phát triển quan hệ và tìm kiếm khách hàng, thị trường mới.
- Tư vấn các giải pháp công nghệ và sản phẩm CNTT đáp ứng nhu cầu khách hàng.
- Tổ chức phối hợp thực hiện hồ sơ dự thầu và đấu thầu.
- Xử lý sự cố, chẩn đoán, giải quyết các vấn đề liên quan đến người dùng (End-user).
- Hỗ trợ người dùng bằng phương thức Remote, telephone, email, chat hoặc đến trực tiếp.
- Khắc phục các lỗi ứng dụng liên quan người dùng cuối (MS Office, AutoCAD, Adobe,…).
- Khắc phục các lỗi liên quan đến phần cứng PC, laptop, máy in, photocopy, scan.
- Xử lý sự cố liên quan mạng (Internet, LAN, Printer, Camera).
- Xử lý lỗi liên quan máy chấm công (timekeeper), thiết bị mạng, UPS, tổng đài.', N'YÊU CẦU ỨNG VIÊN:
- Cao đẳng, Đại học chuyên ngành Ngoại thương, Kinh tế, Quản trị kinh doanh, Công nghệ thông tin, Điện tử viễn thông hoặc có kiến thức về kinh doanh trong ngành CNTT
- Yêu thích công việc kinh doanh/bán hàng trong ngành CNTT;
- Ngoại hình khá, kỹ năng giao tiếp và thuyết trình tốt, có chí tiến thủ cao, đam mê kinh doanh, không ngại khó
- Có khả năng làm việc độc lập và làm việc theo nhóm, khả năng làm việc ở cường độ cao và chịu áp lực tốt
- Giao tiếp tiếng Anh tốt là 1 lợi thế.
- IT HELP-DESK
- Tốt nghiệp Cao đẳng, Đại học CNTT.
- Ưu tiên kiến thức hoặc chứng chỉ CCNA và MCSA (hoặc các chứng chỉ tương đương).
- Tiếng Anh giao tiếp tốt là một lợi thế
- Sẵn sàng di chuyển xa (có phụ cấp).
- Các công việc khác theo yêu cầu từ Line Manager', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_274, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #275: NETWORK (Công ty CMC TSSG)
DECLARE @CId_275 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty CMC TSSG');
IF @CId_275 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NETWORK' AND CompanyID = @CId_275)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NETWORK', N'MÔ TẢ CÔNG VIỆC:
- Xử lý sự cố, cập nhật thông tin và khôi phục dịch vụ của khách hàng trong thời gian cam kết chất lượng dịch vụ.
- Phân tích, phối hợp và giải quyết các nguyên nhân gốc rễ của vấn đề
- Thử nghiệm và cập nhật công việc vá lỗi để chắc chắn hệ thống khách hàng hoạt động và ổn định
- Chủ động làm việc với các đội kinh doanh, về mặt kỹ thuật, để đưa ra các đề xuất và thuyết phục khách hàng hướng hệ thống đáp ứng các tiêu chuẩn thiết kế và các giải pháp liên tục hoàn thiện
- Tuân thủ tự nguyện các nguyên tắc Đối thoại, Phản hồi và Ghi nhận liên tục để xây dựng văn hoá công ty.
- Liên hệ và kết nối với các đối tác thứ 3 trong các tình huống khẩn cấp
- Tham gia vào quá trình chuyển giao để đưa dịch vụ vào trạng thái vận hành
- Hỗ trợ và đóng góp cho các dự án đang thực thi khi được yêu cầu.', N'YÊU CẦU ỨNG VIÊN:
- Kinh nghiệm thực tế từ 6 tháng trong việc cung cấp quản trị và hỗ trợ kỹ thuật cho các doanh nghiệp.
- Có kiến thức về:
- LAN and vLAN: MAC address, unicast, multicast, 802.1q, STP, VTP, SPB, LACP & VLSM. AP & Wireless Controllers: MIMO, WPAx, RADIUS, Channel, WPS
- Router: routing protocols (OSPF, BGP…), ASN, IPv4, IPv6. VPN: Site-To-Site, Client-To-Site.
- Load-balancing/Optimized: round robin, least connections, IP hash, content switching, data caching & compression…
- Firewall, IDS, IPS, IPAM, ACL. 2 Factor Authentication. IAM, Traffic Analysis, Logs Analysis…', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_275, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #276: BACKEND DEVELOPER (Công ty MINERVA)
DECLARE @CId_276 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty MINERVA');
IF @CId_276 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'BACKEND DEVELOPER' AND CompanyID = @CId_276)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'BACKEND DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Phát triển hệ thống web application trong mô hình microservice.
- Phát triển API cho các client trong hệ thống website.
- Nhận yêu cầu và triển khai các endpoint API của PM.
- Làm việc trên nhiều môi trường Windows, Linux....
- Tối ưu hóa hệ thống bảo mật của hệ thống.
- Tham gia phát triển các core system: Email, SMS, Web service, GIS, Message.
- Hỗ trợ team leader đưa ra giải pháp về công nghệ
- Hỗ trợ phát triển hệ thống có lượng traffic cao.
- Công việc cụ thể trao đổi khi phỏng vấn.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Cao đẳng, Đại học chuyên ngành Công nghệ thông tin hoặc các ngành khác có liên quan
- Có ít nhất 1 năm kinh nghiệm làm việc với Nodejs, Python, Java.
- Có ít nhất 1 năm kinh nghiệm sử dụng các framework làm hệ thống microservice (Epress JS, Flask, Spring,..)
- Có kinh nghiệm thực hiện các dự án về website và app.
- Có kinh nghiệm sử dụng message-broker (rabbitMQ)
- Sử dụng thành thạo git.
- Nắm vững kiến thức cơ sở dữ liệu: MySQL, PostgreSQL và MongoDB.
- Ưu tiên ứng viên có kinh nghiệm:
- Có kinh nghiệm làm việc với mô hình Scrum/Agile, Google maps API (hoặc các map API khác) và 1 trong các framework (React, Angular, Vue) là 1 lợi thế lớn.
- Có kiến thức về message broker, rabbitMQ, kafka, CI/CD là 1 lợi thế.
- Có kinh nghiệm sử dụng các cơ sở dữ liệu phi quan hệ (NoSQL): MongoDB, Redis, Cassandra, Neo4j là 1 lợi thế
- Tiếng Anh: Đọc hiểu ngôn ngữ chuyên ngành CNTT.
- Có ý thức trách nhiệm cao trong công việc.
- Có năng lực và khả năng làm việc độc lập, làm việc nhóm tốt.
- Có tinh thần ham học hỏi, chấp nhận đổi mới để hoàn thiện.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_276, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #277: FRONTEND (Công ty MINERVA)
DECLARE @CId_277 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty MINERVA');
IF @CId_277 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'FRONTEND' AND CompanyID = @CId_277)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'FRONTEND', N'MÔ TẢ CÔNG VIỆC:
- Lập trình và phát triển các ứng dụng web/service, xây dựng giao diện người dùng dự trên các nền tảng CSS Frameworks, như boottrap 3,4.
- Phối hợp với DESIGN trong việc xây dựng giao diện, và pubish HTML từ giao diện DESIGN. (Photoshop, AI, XD...)
- Phối hợp với bên BACKEND trong việc phát triển tính năng mới.
- Hô trợ hệ thống website chạy được tốt trên các trình duyệt khác nhau, kích thước khác nhau, các nền tảng như Mobile. (Responsive)
- Phát triển các tính năng mới cho website theo yêu cầu người dùng.
- Làm việc, phối hợp công việc theo nhóm dưới sự phân công công việc của quản lý dự án
- Sử dụng 3dsmax dựng hình những đối tượng sau: Nhà cửa, con người, thú vật, các vật dụng trong môi trường xung quanh như phố xá, bàn ghế, máy móc, xe cộ.
- Sử dụng Photoshop, Substance Painter, Zbrush ( biết thì càng tốt) để tả chất liệu cho các mô hình trên.
- Sử dụng phần mềm 3Ds Max, Maya hoặc Blender để làm diễn hoạt cho nhân vật và môi trường.
- Hiện thực hóa các chuyển động
- Làm chuyển động các nhân vật
- Tạo hiệu ứng (Skill effect, weather, ...)', N'YÊU CẦU ỨNG VIÊN:
- Từ 1 năm kinh nghiệm làm việc với HTML, CSS, JS, jQuery, ReactJS.…
- Thành thạo gỡ lỗi và kiểm tra hiệu suất trên trình duyệt, hệ thống mobile....
- Biết sử dụng GIT, Photoshop, Bootstrap, LESS, SASS.
- Sẵn sàng học hỏi phương pháp và kỹ thuật mới.
- Cẩn thận, kiên nhẫn và sẵn sàng học hỏi các công nghệ mới.
- Chịu được áp lực công việc.
- Có kỹ năng phân tích và giải quyết vấn đề.
- Có khả năng làm việc độc lập và theo nhóm.
- Ưu tiên ứng viên có kinh nghiệm:
- Ứng viên có khả năng học hỏi nhanh.
- Có kiến thức và kinh nghiệm liên quan đến: ERP, CRM, E-Commerce or mobile apps.
- Có tư duy tốt về phân tích hệ thống.
- Có khả năng làm việc dưới áp lực cao.
- Có kỹ năng tổ chức và phân tích tốt với trình độ kỹ thuật cao.
- JUNIOR ARVR 3D ARTIST
- Có khả năng giao tiếp, trình bày, chia sẻ, đóng góp ý kiến và cũng biết phản biện.
- Có năng lực về 3dsmax, Unwrap, Photoshop, Substance Painter,
- Có mắt thẩm mỹ, biết ước lượng tỉ lệ
- Có trí nhớ tốt.
- Ưu tiên biết Unity trong phạm vi xử lý model import, hiểu về chất liệu, ánh sáng cơ bản
- JUNIOR ARVR ANIMATION
- Có khả năng tạo bones cho các character.
- Có khả năng sáng tạo và thực hiện  các diễn hoạt đơn giản và phức tạp theo yêu cầu của dự án.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_277, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #278: JUNIOR ARVR DEVELOPER (Công ty MINERVA)
DECLARE @CId_278 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty MINERVA');
IF @CId_278 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'JUNIOR ARVR DEVELOPER' AND CompanyID = @CId_278)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'JUNIOR ARVR DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Sử dụng các phần mềm 3D Game Engine như là Unity hoặc Unreal để lập trình. Ngôn ngữ sử dụng C#, C++…
- Lập trình cho các ứng dụng AR/VR cho các nền tảng như các kính HTC Vive,Occulus Rifts, Hololens 2 hoặc là Mobile.
- Làm việc, phối hợp công việc theo nhóm dưới sự phân công công việc của quản lý dự á
- Sử dụng các phần mềm 3D Game Engine như là Unity hoặc Unreal để có thể sắp xếp các đối tượng vật thể và nhân vật 3D từ các 3D artists. Phối ánh sáng, hiệu ứng và môi trường để tạo ra được các 3D scene thẩm mỹ, cân đối và hài hòa.
- Có thể sáng tạo các kịch bản cho ứng dụng AR/VR.
- Làm việc, phối hợp công việc theo nhóm dưới sự phân công công việc của quản lý dự án.', N'YÊU CẦU ỨNG VIÊN:
- Biết sử dụng một trong phần mềm sau: 3D Game Eninge Unity hoặc Unreal (Sẽ được đào tạo nếu chưa có kiến thức).
- Có khả năng tư duy luận lý lập trình tốt.
- Có kiến thức về toán học 3D là một lợi thế.
- JUNIOR ARVR DESIGNER
- Biết sử dụng một phần mềm sau: 3D Game Eninge Unity hoặc Unreal (Sẽ được đào tạo nếu chưa có kiến thức).
- Biết sử dụng photoshop hoặc các phần mềm xử lý hình ảnh để lên design cho UX/UI.
- Nếu có kinh nghiệm từ các vị trí công việc designer là một lợi thế.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_278, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #279: MOBILE DEVELOPER (Công ty MINERVA)
DECLARE @CId_279 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty MINERVA');
IF @CId_279 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'MOBILE DEVELOPER' AND CompanyID = @CId_279)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'MOBILE DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Đảm nhiệm công việc theo yêu cầu phát triển ứng dụng.
- Tham gia vào quá trình phát triển các sản phẩm online.
- Tham gia vào quá trình phát triển ý tưởng, ứng dụng mới.
- Phát triển, nâng cấp và tối ưu các ứng dụng mobile trên các nền tảng Android hoặc iOS.
- Thiết kế tính năng tương tác (touch, zoom & pan…) và UI/UX cho các giao diện mobile.
- Phát triển các ứng dụng Mobile App trong lĩnh vực Nông nghiệp.
- Các ứng dụng trong quản lý doanh nghiệp, quản lý sản xuất, nhân sự.
- Các ứng dụng dự báo.
- Các ứng dụng quản lý chuỗi.', N'YÊU CẦU ỨNG VIÊN:
- Ứng viên từ: 0 – 3 năm kinh nghiệm, cơ hội cho cả các bạn mới ra trường.
- Tốt nghiệp Cao đẳng/Đại học chuyên ngành: Công Nghệ Thông Tin, Công Nghệ Phần Mềm.
- Có kỹ năng và kiến thức chuyên sâu về Objective-C, Swift hoặc Android SDK.
- Có kinh nghiệm với các framework như Core Data, Core Animation, chuẩn mực thiết kế UI/UX
- Có kiến thức sử dụng hệ quản trị cơ sở dữ liệu như: SQLite, Realm, …
- Biết sử dụng các công cụ như Git, SVN, Jira …
- Có kiến thức về xây dựng các thư viện bằng ngôn ngữ bậc thấp như C là lợi thế.
- Có kiến thức design pattern
- Có kiến thức tốt về JSON, REST Api, Thread, Tối ưu hóa bộ nhớ.
- Hiểu biết tốt về lập trình OOP
- Đọc hiểu tài liệu tiếng Anh tốt.
- Làm việc độc lập/đội nhóm tốt, Siêng năng, ham học hỏi, có trách nhiệm với công việc.
- Có khả năng chịu áp lực công việc cao, tư duy logic tốt.
- Ưu tiên ứng viên có kinh nghiệm:
- Ứng viên có khả năng học hỏi nhanh
- Có kiến thức và kinh nghiệm liên quan đến: ERP, CRM, E-Commerce or mobile apps là lợi thế rất lớn
- Có tư duy tốt về phân tích hệ thống
- Am hiểu về một số quy trình nghiệp vụ như: quản lý hàng hóa, quản trị bán hàng (bán lẻ, bán sỉ), chuỗi cung ứng, kế toán, …
- Có khả năng làm việc dưới áp lực cao
- Có kỹ năng tổ chức và phân tích tốt với trình độ kỹ thuật cao
- Xem chi tiết từng Job tại File đính kèm.
- ​
- 927 Trần Hưng Đạo, phường 01, quận 05, TPHCM
- Làm việc từ thứ 2 đến thứ 6
- Đính kèm:', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_279, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #280: NHÂN VIÊN AN NINH THÔNG TIN (Ngân hàng VIETBANK)
DECLARE @CId_280 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Ngân hàng VIETBANK');
IF @CId_280 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN AN NINH THÔNG TIN' AND CompanyID = @CId_280)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN AN NINH THÔNG TIN', N'MÔ TẢ CÔNG VIỆC:
- Giám sát, phân tích và ứng phó sự cố ATTT hạ tầng hệ thống, mạng và ứng dụng.
- Chủ động, phối hợp tìm hiểu các chiến dịch tấn công APT có khả năng ảnh hưởng đến hệ thống.
- Thực hiện kiểm thử (Penetration Tests), rà soát kiến trúc an ninh ứng dụng theo yêu cầu.
- Phối hợp hiệu quả với các bên liên quan khác như IT, nghiệp vụ để giải quyết các yêu cầu bảo mật.
- Hiệu chỉnh cấu hình kỹ thuật cho các giải pháp bảo mật nhằm tăng cường độ chính xác
- Hỗ trợ thực hiện Đánh giá rủi ro Third-Party Risk Assessment, theo dõi và cập nhật tài liệu chứng cứ chứng minh.
- Nền tảng vận hành SIEM, SOC và các giải pháp Giám sát ATTT khác.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Cao Đẳng trở lên chuyên ngành CNTT, An ninh thông tin.
- Nghe, nói, đọc hiểu tài liệu chuyên ngành Tiếng Anh.
- An ninh Mạng, Bảo mật Hệ thống, Mạng.
- Kiến thức về an toàn thông tin, bảo mật ứng dụng.
- Kiến thức về các hệ thống CNTT khác.
- Tối thiểu 2–3 năm kinh nghiệm thực hiện công việc về bảo mật.
- Có kinh nghiệm trong lĩnh vực Tài chính – Ngân hàng là một ưu tiên.  ​​', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_280, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #281: LẬP TRÌNH VIÊN (Công ty BITTO SOLUTION)
DECLARE @CId_281 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty BITTO SOLUTION');
IF @CId_281 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'LẬP TRÌNH VIÊN' AND CompanyID = @CId_281)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'LẬP TRÌNH VIÊN', N'MÔ TẢ CÔNG VIỆC:
- Tham gia làm việc tại các dự án phần mềm cho các quốc gia Úc, Nhật, Việt Nam.
- Thực hiện các công việc được giao của trưởng nhóm.
- Sửa chữa, khắc phục các lỗi lập trình.', N'YÊU CẦU ỨNG VIÊN:
- Yêu cầu bắt buộc
- Có kinh nghiệm về một trong số các ngôn ngữ lập trình: React Js, Vue Js, Node Js, Java/Java Script, React native, PHP, Python, .Net.
- Có tính kỷ luật cao và trách nhiệm trong công việc.
- Có khả năng làm việc nhóm và giao tiếp tốt.
- Ưu tiên
- Nắm bắt nhanh xu hướng công nghệ mới.
- Có khả năng giao tiếp thành thạo Tiếng Anh hoặc Tiếng Nhật.
- Quyền lợi và chế độ:
- Có cơ hội onsite ở văn phòng tại Nhật, Úc.
- Cơ hội làm việc trong các dự án quốc tế lớn với các chuyên gia hàng đầu trong lĩnh vực công nghệ thông tin.
- Mức lương, thưởng
- Mức hấp dẫn cạnh tranh với thị trường.
- Thưởng tháng lương thứ 13.
- Được hưởng BHXH, BHYT, BHTN theo chế độ nhà nước ban hành.
- Được hưởng 15 ngày phép mỗi năm
- Thời gian làm việc
- Giờ làm việc: Từ 8h00 đến 17h00
- Ngày làm việc: Từ thứ 2 đến thứ 6​
- ​', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_281, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #282: DEVELOPER (Công ty VIHAT)
DECLARE @CId_282 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VIHAT');
IF @CId_282 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'DEVELOPER' AND CompanyID = @CId_282)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phát triển các sản phẩm của công ty theo yêu cầu của khách hàng và của ban giám đốc.
- Phân tích yêu cầu, thiết kế chức năng, database.
- Lập trình phát triển các tính năng của sản phẩm theo mô hình Microservice.
- Thực hiện công việc theo mô hình Agile Scrum, lập kế hoạch, thực hiện, kiểm soát và báo cáo công việc theo từng Sprint.
- Chi tiết công việc khác trao đổi trực tiếp khi phỏng vấn.', N'YÊU CẦU ỨNG VIÊN:
- Có thể làm việc độc lập hoặc với một nhóm theo yêu cầu.
- Tinh thần trách nhiệm cao, cần thận và tỉ mỉ trong công việc.
- Khả năng học hỏi và research nhanh.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_282, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #283: BACK-END DEVELOPER (Công ty VIHAT)
DECLARE @CId_283 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VIHAT');
IF @CId_283 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'BACK-END DEVELOPER' AND CompanyID = @CId_283)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'BACK-END DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Phân tích yêu cầu, thiết kế chức năng, database.
- Lập trình phát triển các tính năng của sản phẩm theo mô hình Microservice.
- Thực hiện công việc theo mô hình Agile Scrum, lập kế hoạch, thực hiện, kiểm soát và báo cáo công việc theo từng Sprint', N'YÊU CẦU ỨNG VIÊN:
- Thành thạo Java framework, RestAPI và thiết kế cơ sở dữ liệu (MSSQL/MySQL/PostgresQL/MongoDB).
- Hiểu rõ kiến thức về MVC, OOP sử dụng source version control (Git).
- Có thể làm việc độc lập hoặc với một nhóm theo yêu cầu.
- Tinh thần trách nhiệm cao, cần thận và tỉ mỉ trong công việc.
- Khả năng học hỏi và research nhanh.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_283, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #284: FRONT-END DEVELOPER (Công ty VIHAT)
DECLARE @CId_284 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VIHAT');
IF @CId_284 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'FRONT-END DEVELOPER' AND CompanyID = @CId_284)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'FRONT-END DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Phát triển sản phẩm của công ty sử dụng ReactJS, NextJS.
- Thực hiện công việc theo mô hình Agile Scrum, lập kế hoạch, thực hiện, kiểm soát và báo cáo công việc theo từng Sprint.', N'YÊU CẦU ỨNG VIÊN:
- Sử dụng HTML, CSS, Javascript, JQuery, Boostrap, Responsive.
- Có thể làm việc độc lập hoặc với một nhóm theo yêu cầu.
- Tinh thần trách nhiệm cao, cần thận và tỉ mỉ trong công việc.
- Khả năng học hỏi và research nhanh.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_284, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #285: BACK-END DEVELOPER (JAVA) (Công ty VIHAT)
DECLARE @CId_285 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VIHAT');
IF @CId_285 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'BACK-END DEVELOPER (JAVA)' AND CompanyID = @CId_285)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'BACK-END DEVELOPER (JAVA)', N'MÔ TẢ CÔNG VIỆC:
- Phân tích yêu cầu, thiết kế chức năng, database.
- Lập trình phát triển các tính năng của sản phẩm theo mô hình Microservice.
- Thực hiện công việc theo mô hình Agile Scrum, lập kế hoạch, thực hiện, kiểm soát và báo cáo công việc theo từng Sprint.', N'YÊU CẦU ỨNG VIÊN:
- Thành thạo Java framework, RestAPI và thiết kế cơ sở dữ liệu (MSSQL/MySQL/PostgresQL/MongoDB).
- Hiểu rõ kiến thức về MVC, OOP sử dụng source version control (Git).
- Có thể làm việc độc lập hoặc với một nhóm theo yêu cầu.
- Tinh thần trách nhiệm cao, cần thận và tỉ mỉ trong công việc.
- Khả năng học hỏi và research nhanh.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_285, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #286: BACK-END DEVELOPER (.NET) (Công ty VIHAT)
DECLARE @CId_286 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VIHAT');
IF @CId_286 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'BACK-END DEVELOPER (.NET)' AND CompanyID = @CId_286)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'BACK-END DEVELOPER (.NET)', N'MÔ TẢ CÔNG VIỆC:
- Phát triển sản phẩm của công ty sử dụng công nghệ của Microsoft bao gồm .NET, SQL Server and và nhiều công nghệ liên quan khác.
- Xây dưng hệ thống đáp ứng hàng triệu request mỗi ngày.', N'YÊU CẦU ỨNG VIÊN:
- Có kinh nghiệm về lập trình Web với ASP.NET, EntityFramwork, MVC / SQL Server ít nhất 6 tháng (có thể là kinh nghiệm trong trường).', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_286, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #287: MOBILE DEVELOPER (Công ty VIHAT)
DECLARE @CId_287 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty VIHAT');
IF @CId_287 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'MOBILE DEVELOPER' AND CompanyID = @CId_287)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'MOBILE DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phát triển các sản phẩm của công ty theo yêu cầu của khách hàng và của ban giám đốc.
- Tham gia dự án từ giai đoạn phân tích, thiết kế đến hoàn thiện sản phẩm.
- Cơ hội trải nghiệm và ứng dụng nhiều công nghệ mới trong sản phẩm. Chi tiết công việc khác trao đổi trực tiếp khi phỏng vấn.
- Chi tiết công việc khác trao đổi trực tiếp khi phỏng vấn.
- Thiết kế ấn phẩm quảng cáo: Digital Banner, Poster, Brochure, backgrop, phục vụ cho website, facebook, linkedin, youtube,…
- Xây dựng ý tưởng theo yêu sản phẩm và yêu cầu của các phòng ban.
- Hỗ trợ công việc của các bộ phận khác như Nhân Sự, Kinh doanh, Event.', N'YÊU CẦU ỨNG VIÊN:
- Am hiểu Framework React-Native, sử dụng tốt IDE để phát triển (Android Studio, Visual Studio, Xcode, Robo3T, Postgresh Sql).
- Đại Học, Cao Đẳng chuyên ngành.
- Có khả năng xử lý tình huống tốt, cẩn thận, trách nhiệm cao trong công việc.
- Có khả năng đọc hiểu nắm bắt folow dự án và nắm bắt code nhanh.
- CREATIVE DESIGNER
- Mỗi ngày bạn vào công ty, thì i zỳ bạn chỉ xài những phần mềm bạn rành nhất như là:
- Adobe Photoshop, Illustrator, InDesign … lâu lâu ngồi rảnh lấy paint ra vẽ vài tấm hình Chibi đăng facebook để các Sếp vô like.
- Primiere, After Effect…. làm film/video 2D, 2.5D, BêĐ,… sương sương nhưng có thể được đào tạo và hướng dẫn thêm.
- Bạn không cần kinh nghiệm. Hồi xưa khi mới bắt đầu đi làm, ngạc nhiên thay, chúng tôi cũng không có kinh nghiệm. Tự nhiên kinh nghiệm ở đâu nó đến thôi, giờ muốn đuổi kinh nghiệm đi cũng không được nữa.
- Bạn nên có tính cẩn thận, tỉ mỉ, chi tiết, có khả năng tập trung tư duy sáng tạo, phân tích nội dung thiết kế, chuyển tải ý tưởng và giao tiếp tốt.
- Kèm theo thái độ tích cực, học hỏi nhanh, không ngại khó, không ngại thay đổi.
- Đam mê trong lĩnh vực Designer và Creative của Marketing (đặc biệt về “Tiếp thị sản phẩm công nghệ”).
- Tinh thần cầu tiến, và học hỏi.
- Thích và hiểu về văn hóa KHỞI NGHIỆP
- Xem thêm chi tiết công việc tại file đính kèm.
- ​
- PHÒNG NHÂN SỰ', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_287, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #288: WEB DEVELOPER (Công ty LIFULL)
DECLARE @CId_288 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty LIFULL');
IF @CId_288 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'WEB DEVELOPER' AND CompanyID = @CId_288)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'WEB DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Phát triển các dự án phần mềm của công ty và khách hàng, chủ yếu là lập trình web.
- Được training để phát triển trên nền tảng điện toán đám mây AWS, Azure,…
- Được training để phát triển sản phẩm theo Agile.
- Được training kỹ năng làm việc HORENSO của người Nhật để hoàn thành công việc được giao.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Lương tháng 13.
- Giải thưởng MVP cho nhân viên xuất sắc của mỗi quý và của năm.
- Nghỉ lễ theo luật lao động và cộng thêm 3 ngày nghỉ khác do công ty quyết định.
- Ngoài 12 ngày phép mỗi năm thì cứ mỗi 2 năm sẽ được cộng thêm một ngày phép.
- Hầu như không OT; OT sẽ được trả lương theo luật lao động.
- Bảo hiểm sức khỏe và tai nạn cho toàn bộ nhân viên chính thức. (UIC Insurance)
- Du lịch công ty mỗi năm, khám sức khỏe định kỳ mỗi năm.
- Tiệc công ty mỗi tháng, Tea break 2 buổi/tuần,...và các hoạt động dã ngoại thú vị khác.
- Tiền mừng sinh nhật. (1,000,000 VND).
- Tiền hiếu hỉ; Tiền lì xì vào Tết Âm lịch; Tiền mừng vào các dịp lễ. (Quốc tế phụ nữ, 30/04-01/05, Quốc tế thiếu nhi, Tết Dương Lịch,..).
- Trợ cấp team building. (500,000 VND/Nhân viên).
- Lớp học Tiếng Nhật miễn phí.
- Trợ cấp lệ phí thi lấy những chứng chỉ chuyên môn.
- Chính sách thưởng khi nhân viên công ty giới thiệu nhân sự mới.
- Bãi giữ xe miễn phí 24/7.
- ​
- Website: https://lifull-tech.vn/en', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm 4 hoặc sinh viên mới tốt nghiệp chuyên ngành CNTT, Khoa học máy tính, Điện tử viễn thông hoặc các ngành liên quan, không yêu cầu kinh nghiệm. Có thể làm việc full time (từ thứ 2 đến thứ 6, 8:00 đến 17:00).
- Có khả năng giải quyết vấn đề, hoà đồng, có tinh thần làm việc theo nhóm.
- Có tinh thần học hỏi, nắm bắt ngôn ngữ lập trình mới nhanh, mong muốn được phát triển kỹ thuật.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_288, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #289: (NHÂN VIÊN THIẾT KẾ ĐỒ HOẠ) (Công ty E-GROUPS)
DECLARE @CId_289 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty E-GROUPS');
IF @CId_289 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'(NHÂN VIÊN THIẾT KẾ ĐỒ HOẠ)' AND CompanyID = @CId_289)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'(NHÂN VIÊN THIẾT KẾ ĐỒ HOẠ)', N'MÔ TẢ CÔNG VIỆC:
- Thiết kế các ấn phẩm liên quan đến bộ nhận diện thương hiệu công ty.
- Lên ý tưởng và thiết kế sản phẩm phục vụ cho việc quảng cáo online và các kênh truyền thông: banner, cover photo, ảnh động flash, infographic, email marketing...
- Lên ý tưởng và thiết kế các sản phẩm phục vụ truyền thông offline: standee, banner, backdrop, thư mời, tờ rơi, voucher...
- Biết khai thác tốt các nguồn thông tin và tư liệu trên Internet.
- Đóng góp ý tưởng cho các sự kiện và chiến dịch Marketing của Công ty.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Môi trường làm việc năng động, trẻ trung, hòa đồng.
- Được hưởng các chế độ nghỉ phép, nghỉ lễ, nghỉ Tết, bảo hiểm xã hội… theo quy định của Nhà nước.
- Công việc ổn định, lâu dài.', N'YÊU CẦU ỨNG VIÊN:
- 1 năm kinh nghiệm vị trí tương đương.
- Có tư duy mỹ thuật, phối màu chuyên nghiệp và khoa học.
- Có năng khiếu, cảm nhận mỹ thuật tốt về màu và hình.
- Có khả năng tư duy sáng tạo, biết lắng nghe, nắm bắt nhanh và chính xác yêu cầu của cấp trên.
- Sử dụng thành thạo Illustrator, Indesign, Photoshop…', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_289, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #290: NODEJS / REACT JS DEVELOPER (Công ty E-GROUPS)
DECLARE @CId_290 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty E-GROUPS');
IF @CId_290 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NODEJS / REACT JS DEVELOPER' AND CompanyID = @CId_290)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NODEJS / REACT JS DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phân tích, thiết kế và phát triển sản phẩm sử dụng ReactJS, NodeJS.
- Nghiên cứu và học hỏi công nghệ mới để ứng dụng vào dự án.
- Chi tiết trao đổi trong buổi phỏng vấn

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Chế độ đãi ngộ cao, thu nhập lên tới 1000$.
- Lương thưởng và theo dự án   BHYT, BHXH, Bảo hiểm thất nghiệp theo quy định nhà nước.
- Company trip hàng năm, tiệc sinh nhật hàng tháng.
- Môi trường làm việc thân thiện,trẻ trung, hòa đồng, thoải mái để nhân viên được tự do phát triển hết khả năng của mình.
- Thời gian làm việc: 8g-17g30, thứ 2- trưa thứ 7, CN nghỉ.', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức tốt về HTML5, CSS, Javascript.
- Ít nhất 1 năm kinh nghiệm về lập trình ReactJS, NodeJS lập trình Front-end.
- Nhanh nhẹn, hòa đồng, khả năng research và tự học tốt, tinh thần trách nhiệm cao trong công việc.
- Có hiểu biết về testing framework.
- Biết về Redux, WebSockets, Async, Webpack là 1 lợi thế.', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_290, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #291: REACT NATIVE (MOBILE APP) (Công ty E-GROUPS)
DECLARE @CId_291 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty E-GROUPS');
IF @CId_291 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'REACT NATIVE (MOBILE APP)' AND CompanyID = @CId_291)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'REACT NATIVE (MOBILE APP)', N'MÔ TẢ CÔNG VIỆC:
- Xây dựng và triển khai các dự án, tham gia phát triển các dự án Mobile App của công ty sử dụng ngôn ngữ lập trình với React-Native.
- Trực tiếp tham gia cùng mọi người trong team và các bộ phận khác (design, backend, chăm sóc khách hàng,...) phát triển tính năng.
- Tìm hiểu các công nghệ mới, giúp nâng cao hiệu suất, khả năng mở rộng ứng dụng.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thu nhận nhiều kinh nghiệm và kỹ năng lập trình từ nhiều dự án, nền tảng và hệ thống khác nhau.
- Được làm việc trong môi trường năng động, minh bạch và chuyên nghiệp.
- Hưởng Chính sách BHXH, BHYT và các phúc lợi khác theo đúng quy định của Luật lao động và của Công ty.
- Tham gia company trip hàng năm.
- Có cơ hội tăng lương trước thời hạn. Được hưởng lương tháng thứ 13 và thưởng theo tiến độ dự án.
- Hưởng lương làm việc ngoài giờ.
- Làm việc từ 8g-17g30, thứ 2 - trưa thứ 7, CN nghỉ.', N'YÊU CẦU ỨNG VIÊN:
- Có trên 1 năm kinh nghiệm trở lên phát triển ứng dụng mobile trên nền React-Native.
- Nắm vững kiến thức về JavaScript, RESTfull API.
- Có kiến thức về iOS/Android SDK.
- Biết tối ưu hiệu năng của ứng dụng.
- Có kiến thức lập trình hướng đối tượng.
- Ưu tiên có kinh nghiệm đưa ứng dụng lên Apple Store và Play Store.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_291, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #292: ​LẬP TRÌNH NHÚNG (IOT/ EMBEDDED) (Công ty E-GROUPS)
DECLARE @CId_292 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty E-GROUPS');
IF @CId_292 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'​LẬP TRÌNH NHÚNG (IOT/ EMBEDDED)' AND CompanyID = @CId_292)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'​LẬP TRÌNH NHÚNG (IOT/ EMBEDDED)', N'MÔ TẢ CÔNG VIỆC:
- Tham gia nghiên cứu phát triển sản phẩm IOT phục vụ nông nghiệp.
- Tham gia sản xuất các sản phẩm điện tử.
- Thiết kế và thử nghiệm mạch điện tử.
- Lập trình firmware cho thiết bị mới.
- Bảo trì, nâng cấp tối ưu hóa thiết bị có sẵn.
- Công việc chi tiết hơn sẽ trao đổi khi phỏng vấn.', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức cơ bản về mạch điện tử, ngôn ngữ lập trình C/C++
- Có kinh nghiệm sử dụng một trong các loại vi điểu khiển như: Pic,  STM32, ESP...
- Có kinh nghiệm thiết kế mạch bằng một trong các loại phần mềm: Altium, Allegro, Orcad, Kicad.
- Đọc hiểu tài liệu kĩ thuật bằng tiếng Anh.
- Tốt nghiệp chuyên ngành Điện, Điện tử, Điện tử viễn thông, Cơ điện tử,…
- Có tinh thần học hỏi, chịu áp lực trong công việc.
- Có khả năng làm việc độc lập hoặc theo nhóm.
- Sức khỏe tốt, trung thực & có tâm huyết với công việc.
- Độ tuổi: Không giới hạn.​​
- Tên công ty: CTY TNHH TMDV EG VIỆT NAM
- Địa chỉ: 294 Khuông Việt, P. Phú Trung, Q. Tân Phú, Tp.HCM', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_292, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #293: WEB APPLICATION DEVELOPER INTERN (CÔNG TY TO SOLUTIONS)
DECLARE @CId_293 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY TO SOLUTIONS');
IF @CId_293 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'WEB APPLICATION DEVELOPER INTERN' AND CompanyID = @CId_293)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'WEB APPLICATION DEVELOPER INTERN', N'MÔ TẢ CÔNG VIỆC:
- Số lượng tuyển dụng: 4
- Phát triển những hệ thống training trên nền tảng web theo yêu cầu của bộ phận đào tạo.
- Phụ trách từ front end đến back end cho từng màn hình, chức năng của hệ thống theo sự phân công của leader bộ phận đào tạo.
- Phụ trách Unit test tất cả những màn hình, chức năng mình đã phát triển trước khi chuyển qua cho bộ phận QC/Tester.
- Báo cáo công việc trực tiếp cho Leader bộ phận đào tạo.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Hỗ trợ chi phí đi lại, ăn uống trong thời gian thực tập.
- Có thể tham gia làm việc bán thời gian trong thời gian đi học hoặc trở thành nhân viên chính thức sau khi tốt nghiệp.
- Được tham gia các hoạt động xây dựng đội nhóm mỗi quý.
- Môi trường làm việc trẻ, năng động, tích cực.
- Môi trường thực hành tiếng nước ngoài, dễ dàng nâng cao khả năng ngoại ngữ, phát triển kỹ năng mềm cho bản thân.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối Đại Học/Cao Đẳng chuyên ngành CNTT.
- Có kiến thức về lập trình web ASP.net, các ngôn ngữ jQuery, CSS, HTML, C#, Database: SQLServer...
- Chịu học hỏi, trách nhiệm, nhiệt tình, chủ động trong công việc.
- Có nguyện vọng gắn bó lâu dài với Công ty.
- Biết tiếng Nhật là một lợi thế.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_293, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #294: QC/ TESTER (CÔNG TY TO SOLUTIONS)
DECLARE @CId_294 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY TO SOLUTIONS');
IF @CId_294 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'QC/ TESTER' AND CompanyID = @CId_294)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'QC/ TESTER', N'MÔ TẢ CÔNG VIỆC:
- Số lượng tuyển dụng: 2
- Nghe giải thích nghiệp vụ hệ thống từ leader của bộ phận đào tạo, dựa trên tài liệu thiết kế để test hệ thống, phát hiện lỗi, đảm bảo hệ thống chạy đúng với yêu cầu của bộ phận đào tạo.
- Báo cáo công việc trực tiếp cho Leader bộ phận đào tạo.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Hỗ trợ chi phí đi lại, ăn uống trong thời gian thực tập.
- Có thể tham gia làm việc bán thời gian trong thời gian đi học hoặc trở thành nhân viên chính thức sau khi tốt nghiệp.
- Được tham gia các hoạt động xây dựng đội nhóm mỗi quý.
- Môi trường làm việc trẻ, năng động, tích cực.
- Môi trường thực hành tiếng nước ngoài, dễ dàng nâng cao khả năng ngoại ngữ, phát triển kỹ năng mềm cho bản thân.
- CÔNG TY TNHH TO SOLUTIONS VIỆT NAM
- Địa chỉ: 179 Nguyễn Cư Trinh, Quận 1, Tp.HCM', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên năm cuối Đại Học/Cao Đẳng chuyên ngành CNTT.
- Có kiến thức về lập trình web ASP.net, các ngôn ngữ jQuery, CSS, HTML, C#, Database: SQLServer...
- Chịu học hỏi, trách nhiệm, nhiệt tình, chủ động trong công việc.
- Có nguyện vọng gắn bó lâu dài với Công ty.
- Biết tiếng Nhật là một lợi thế.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_294, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #295: KỸ SƯ MẠNG (CÔNG TY KDDI)
DECLARE @CId_295 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY KDDI');
IF @CId_295 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'KỸ SƯ MẠNG' AND CompanyID = @CId_295)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'KỸ SƯ MẠNG', N'MÔ TẢ CÔNG VIỆC:
- Phụ trách việc khảo sát, thiết lập, kiểm tra và bảo trì đường truyền mạng của khách hàng.
- Phụ trách kế hoạch kiểm tra L1/L2/L3 IP, tunnel, QOS và đáp ứng các tiêu chuẩn của hệ thống mạng KDDI.
- Hỗ trợ kỹ thuật cho bộ phận Điều hành mạng và dịch vụ Cloud.
- Giám sát tình trạng, chất lượng đường truyền mạng của khách hàng trên phạm vi toàn cầu.
- Liên lạc, liên kết với các đối tác (nhà mạng trên toàn cầu) để xử lý sự cố mạng cho khách hàng.
- Thời gian làm việc:  Ca sáng (8:00 – 20: 00) và Ca tối (20:00 – 8:00) (Trung bình 40 tiếng / tuần)', N'YÊU CẦU ỨNG VIÊN:
- Yêu cầu chuyên ngành Công Nghệ Thông Tin, Mạng Máy Tính, Điện Tử Viễn Thông.
- Tiếng Anh giao tiếp tốt.
- Thái độ tích cực, sẵn sàng học hỏi.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_295, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #296: NHÂN VIÊN CHĂM SÓC KHÁCH HÀNG (CÔNG TY KDDI)
DECLARE @CId_296 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY KDDI');
IF @CId_296 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN CHĂM SÓC KHÁCH HÀNG' AND CompanyID = @CId_296)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN CHĂM SÓC KHÁCH HÀNG', N'MÔ TẢ CÔNG VIỆC:
- Duy trì và giám sát các dịch vụ mạng mà tập đoàn KDDI cung cấp cho khách hàng.
- Xử lý sự cố xảy ra với đường truyền mạng của khách hàng
- Báo cáo cho khách hàng về tình trạng của dịch vụ
- Liên hệ và hợp tác với các nhà mạng đối tác trên toàn cầu để xử lý sự cố cho khách hàng.
- Phân tích, báo cáo tình trạng sự cố cho quản lý.
- Cung cấp giải pháp để cải thiện và nâng cao chất lượng dịch vụ
- Thời gian làm việc: Ca sáng (8:00 – 20: 00) và Ca tối (20:00 – 8:00) (Trung bình 40 tiếng / tuần)', N'YÊU CẦU ỨNG VIÊN:
- Không yêu cầu chuyên ngành.
- Tiếng Anh giao tiếp tốt.
- Thái độ tích cực, sẵn sàng học hỏi', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_296, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #297: NHÂN VIÊN ĐIỀU PHỐI GIAO HÀNG (CÔNG TY KDDI)
DECLARE @CId_297 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY KDDI');
IF @CId_297 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN ĐIỀU PHỐI GIAO HÀNG' AND CompanyID = @CId_297)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN ĐIỀU PHỐI GIAO HÀNG', N'MÔ TẢ CÔNG VIỆC:
- Tiếp nhận đơn hàng từ bộ phận Sales tại Nhật và triển khai với các nhà mạng đối tác trên toàn cầu.
- Làm việc với các nhà mạng trên toàn cầu để triển khai đơn hàng theo yêu cầu khách hàng.
- Theo dõi và giám sát tiến trình thực hiện đơn hàng của đối tác nhằm đảm bảo tiến độ, đồng thời báo cáo tình hình cho bộ phận Sales bên Nhật.
- Tuân thủ quy trình làm việc để đảm bảo hiệu quả và an toàn.
- Thời gian làm việc: 8:00 – 17:00 (Thứ Hai – Thứ Sáu)', N'YÊU CẦU ỨNG VIÊN:
- Không yêu cầu chuyên ngành.
- Tiếng Anh giao tiếp tốt + tiếng Nhật trình độ tương đương N3.
- Thái độ tích cực, sẵn sàng học hỏi.
- Xem chi tiết từng Job tại File đính kèm.
- Liên hệ ứng tuyển:', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_297, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #298: JAVA FRESHER (CÔNG TY FSoft)
DECLARE @CId_298 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FSoft');
IF @CId_298 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'JAVA FRESHER' AND CompanyID = @CId_298)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'JAVA FRESHER', N'MÔ TẢ CÔNG VIỆC:
- Tham gia khóa đào tạo chuyên sâu về lập trình từ 1-3 tháng.
- Trở thành nhân viên chính thức, tham gia các dự án phát triển phần mềm với các khách hàng lớn của Công ty sau khi được đào tạo.
- Địa điểm làm việc: FPT SOFTWARE HO CHI MINH', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức cơ bản và mong muốn học hỏi về ngôn ngữ lập trinh ứng tuyển.
- Nắm vững kiến thức Lập trình hướng đối tượng (OOP), Java Core.
- Tư duy lập trình tốt và yêu thích lập trình Java.
- Có trình độ Anh văn cơ bản (Toeic từ 400).
- Có khả năng đi làm full-time', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_298, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #299: .NET FRESHER (CÔNG TY FSoft)
DECLARE @CId_299 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FSoft');
IF @CId_299 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'.NET FRESHER' AND CompanyID = @CId_299)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'.NET FRESHER', N'MÔ TẢ CÔNG VIỆC:
- Tham gia khóa đào tạo chuyên sâu về lập trình từ 1-3 tháng.
- Trở thành nhân viên chính thức, tham gia các dự án phát triển phần mềm với các khách hàng lớn của Công ty sau khi được đào tạo.
- Địa điểm làm việc: FPT SOFTWARE HO CHI MINH', N'YÊU CẦU ỨNG VIÊN:
- Có kiến thức cơ bản và mong muốn học hỏi về ngôn ngữ lập trinh ứng tuyển.
- Nắm vững kiến thức Lập trình hướng đối tượng (OOP) và C#/.Net
- Tư duy lập trình tốt.
- Có trình độ Anh văn cơ bản (Toeic từ 400).
- Có khả năng đi làm full-time
- TC/AC FRESHER
- Tổng quan công việc:
- Cơ hội trở thành tư vấn hệ thống/ kỹ thuật hệ thống ERP chuyên nghiệp sau Khóa đào tạo tại FPT Software.
- Lấy học viên làm trung tâm: Lộ trình học xây dựng dựa trên trình độ và nhu cầu của chính bạn; đội ngũ giảng viên sẽ theo sát và hướng dẫn.
- Phát triển toàn diện học viên: Ngoài hoàn thiện kiến thức lập trình, khóa học còn phát triển các kỹ năng cá nhân bao gồm kỹ năng mềm (làm việc nhóm, giao tiếp,...), kỹ năng tuyển dụng (viết CV, phỏng vấn) và trải nghiệm các hoạt động văn hóa, thể thao tại công ty.', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_299, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #300: EMBEDDED JUNIOR (CÔNG TY FSoft)
DECLARE @CId_300 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FSoft');
IF @CId_300 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'EMBEDDED JUNIOR' AND CompanyID = @CId_300)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'EMBEDDED JUNIOR', N'MÔ TẢ CÔNG VIỆC:
- Review requirement, specifications and technical design document.
- Create detailed, comprehensive and well-structured test plan, and test case.
- Design, develop and create script using cantata tool.
- Identify, record, document thoroughly and track bugs.
- Perform thorough regression testing when bug resolved.
- Develop and apply testing processes for new and existing products.
- Monitor debugging process results.', N'YÊU CẦU ỨNG VIÊN:
- Talent Student fresher-graduate, final year student, or have more 6 months experience in Embedded System.
- Experience in OOP and unit test.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_300, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #301: JAVA JUNIOR (CÔNG TY FSoft)
DECLARE @CId_301 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FSoft');
IF @CId_301 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'JAVA JUNIOR' AND CompanyID = @CId_301)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'JAVA JUNIOR', N'MÔ TẢ CÔNG VIỆC:
- Lập trình viên Java sẽ tham gia các dự án sử dụng Java, SQL, Hibernate, Spring Framework, Log4J, Checkstyle, Junit5 và các tools (Eclipse, Visual Studio Code, Spring tool Suite, SQL Server, Maven)
- Thiết kế cấu trúc dữ liệu back-end cho mảng web applications và generating stored procedures, functions, scripts và triggers.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên đã/sắp ra trường hoặc có 3 đến 6 tháng kinh nghiệm trong mảng lập trình.
- Tư duy lập trình tốt, có kiến thức cơ bản và mong muốn học hỏi trong lĩnh vực IT.
- Có kỹ năng đọc hiểu thiết kế CSDL, viết và biểu diễn các câu lệnh truy vấn SQL, khả năng viết các đối tượng dùng cho thao tác dữ liệu.
- Có kiến thức chuyên môn về: OOP, Database & Code Design, kiến trúc phần mềm (client-server, MVC), Microservices và Object-oriented analysis và design (OOAD), SQL, Html5, Css3, Javascript, Jquery, Bootstrap 4.
- Có thể sử dụng được ORM Framework, xây dựng được Software Application cơ bản sử dụng các công nghệ phát triển web.
- Có thể giao tiếp tiếng anh cơ bản, hoặc có tiếng nhật là lợi thế.
- Có khả năng đi làm full-time (Thứ 2 - Thứ 6, 8:00 – 17:00).', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_301, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #302: .NET JUNIOR (CÔNG TY FSoft)
DECLARE @CId_302 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FSoft');
IF @CId_302 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'.NET JUNIOR' AND CompanyID = @CId_302)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'.NET JUNIOR', N'MÔ TẢ CÔNG VIỆC:
- Lập trình viên C#/.Net sẽ tham gia các dự án sử dụng ASP.Net, C#, SQL, Entity Framework, MVC, và các công nghệ liên quan khác như (Angular, Typescript), tools, và designs.
- Thiết kế cấu trúc dữ liệu back-end cho mảng web applications và generating stored procedures, functions, scripts và triggers.', N'YÊU CẦU ỨNG VIÊN:
- Sinh viên đã/sắp ra trường hoặc có 3 đến 6 tháng kinh nghiệm trong mảng lập trình.
- Tư duy lập trình tốt, có kiến thức cơ bản và mong muốn học hỏi trong lĩnh vực IT.
- Có kỹ năng đọc hiểu thiết kế CSDL, viết và biểu diễn các câu lệnh truy vấn SQL, khả năng viết các đối tượng dùng cho thao tác dữ liệu.
- Có kiến thức chuyên môn về: OOP, Database & Code Design, kiến trúc phần mềm (client-server, MVC), Microservices và Object-oriented analysis và design (OOAD), SQL, Html5, Css3, Javascript, Jquery, Bootstrap 4.
- Có thể sử dụng được ORM Framework, xây dựng được Software Application cơ bản sử dụng các công nghệ phát triển web.
- Có thể giao tiếp tiếng anh cơ bản, hoặc có tiếng nhật là lợi thế.
- Có khả năng đi làm full-time (Thứ 2 - Thứ 6, 8:00 – 17:00).
- Xem chi tiết từng Job tại File đính kèm.
- Đính kèm:
- FSoft_AutomationTest.docx', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_302, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #303: Khái niệm về ABAP (CÔNG TY FIS)
DECLARE @CId_303 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FIS');
IF @CId_303 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Khái niệm về ABAP' AND CompanyID = @CId_303)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Khái niệm về ABAP', N'MÔ TẢ CÔNG VIỆC:
- Làm việc trực tiếp với Functional team để phân tích và hiểu yêu cầu từ khách hàng.
- Xây dựng, Lập trình phát triển chức năng, báo cáo /bảo trì hệ thống SAP ERP và hỗ trợ kỹ thuật & chức năng cho khách hàng.
- Unit Test trên hệ thống.
- Tư vấn, thực hiện tích hợp các hệ thống (các hệ thống CNTT, IOT, Cloud, BigData, Chatbox, Mobility, Web Apps, AI, RPA, Blockchain), phát triển các sản phẩm riêng biệt cho hoạt động của doanh nghiệp trong dự án.Thực hiện báo cáo và các yêu cầu khác của Quản trị dự án.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành Công nghệ thông tin hoặc có liên quan
- Tốt nghiệp CĐ/ĐH chuyên ngành Công Nghệ Thông Tin/Hệ thống thông tin quản lý/Khoa học máy tính…
- Nắm vững kỹ năng lập trình (OOP) và truy vấn CSDL SQL.
- Có kiến thức về Java, .NET, Basis, Excel VBA.
- Ưu tiên đã có kinh nghiệm lập trình ABAP,
- Ham học hỏi và có tinh thần trách nhiệm.
- Chấp nhận Sinh viên mới ra trường chưa có kinh nghiệm', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_303, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #304: JAVA DEVELOPER (CÔNG TY FIS)
DECLARE @CId_304 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FIS');
IF @CId_304 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'JAVA DEVELOPER' AND CompanyID = @CId_304)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'JAVA DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phân tích, thiết kế và phát triển phần mềm.
- Xây dựng và chỉnh sửa các module, tính năng theo yêu cầu.
- Nghiên cứu công nghệ mới, áp dụng cải tiến business framework.
- Được tham gia toàn bộ quy trình phát triển phần mềm.
- Phát triển bản thân để có cơ hội thử thách trở thành Team Leader trong tương lai.
- Sẽ trao đổi chi tiết thêm khi phỏng vấn.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc tương đương.
- Đã thực tập hoặc đã làm các Project trên nền tảng Java web/Java core.
- Sử dụng thành thạo một trong các hệ quản trị cơ sở dữ liệu MySQL, SQL Server,…
- Kinh nghiệm làm việc với Spring MVC, Spring Boot, Hibernate, Struts, Laravel…
- Có kiến thức làm việc với JavaScript, HTML/CSS, Angular, ReactJS.
- Có hiểu biết mô hình MVC, kiến trúc SOA, Microservices là một lợi thế.
- Có khả năng làm việc độc lập và teamwork.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_304, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #305: .NET DEVELOPER (CÔNG TY FIS)
DECLARE @CId_305 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FIS');
IF @CId_305 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'.NET DEVELOPER' AND CompanyID = @CId_305)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'.NET DEVELOPER', N'MÔ TẢ CÔNG VIỆC:
- Tham gia vào các Dự án phần mềm về SmartCity, Core Banking, Chính phủ điện tử, Doanh nghiệp… theo xu hướng công nghệ Cloud/4.0.
- Nghiên cứu yêu cầu của khách hàng, xây dựng tài liệu thiết kế và code, triển khai giải pháp và unit test.
- Xây dựng và chỉnh sửa các module, tính năng theo yêu cầu.
- Nghiên cứu công nghệ mới, áp dụng cải tiến business framework.
- Được tham gia toàn bộ quy trình phát triển phần mềm.
- Thực hiện báo cáo và các yêu cầu khác của Quản trị dự án.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành Công nghệ thông tin hoặc có liên quan
- Thành thạo C#, ASP.NET và .NET Core framework, MS SQL Server
- Ưu tiên có kinh nghiệm với HTML5, CSS, JavaScript, Boostrap, Webservices
- Có kiến thức và tư duy lập trình hướng đối tượng (OOP).
- Ưu tiên có kiến thức về phân tích thiết kế lập trình và quy trình phát triển phần mềm.
- Có khả năng nghiên cứu và nắm bắt các công nghệ mới.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_305, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #306: NHÂN VIÊN TRIỂN KHAI PHẦN MỀM (CÔNG TY FIS)
DECLARE @CId_306 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FIS');
IF @CId_306 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN TRIỂN KHAI PHẦN MỀM' AND CompanyID = @CId_306)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN TRIỂN KHAI PHẦN MỀM', N'MÔ TẢ CÔNG VIỆC:
- Làm việc trực tiếp với Functional team để phân tích và hiểu yêu cầu từ khách hàng.
- Tư vấn, triển khai, cài đặt hệ thống phần mềm cho các Dự án về Y tế, Chính phủ điện tử, Doanh nghiệp, IHotel…
- Giới thiệu, hướng dẫn và hỗ trợ sử dụng phần mềm sau khi triển khai.
- Kiểm tra phần mềm, đảm bảo chất lượng hệ thống khi triển khai.
- Đào tạo hướng dẫn khách hàng sử dụng phần mềm của công ty.
- Hỗ trợ khách hàng trực tiếp, tận nơi, khi khách hàng có gặp khó khăn trong việc vận hành phần mềm.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc có liên quan
- Kỹ năng giao tiếp tốt, năng động, phân tích đàm phán, giải quyết vấn đề tốt.
- Có khả năng làm việc độc lập và hoàn thành công việc đúng kế hoạch và hiệu quả.
- Khả năng làm việc dưới áp lực cao, làm việc theo nhóm và làm việc độc lập.
- Ưu tiên có kinh nghiệm triển khai phần mềm.
- Ưu tiên có kiến thức cơ bản về cơ sở dữ liệu SQL Server', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_306, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #307: SECURITY ENGINEER (CÔNG TY FIS)
DECLARE @CId_307 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FIS');
IF @CId_307 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SECURITY ENGINEER' AND CompanyID = @CId_307)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SECURITY ENGINEER', N'MÔ TẢ CÔNG VIỆC:
- Thiết kế, xây dựng mô hình hệ thống bảo mật theo nhu cầu khách hàng.
- Tư vấn các giải pháp bảo mật.
- Triển khai và xử lý các sự cố liên quan đến bảo mật.
- Làm việc với Hãng/ nhà cung cấp để tư vấn và triển khai các giải pháp bảo mật.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc có liên quan.
- Thành thạo ít nhất một trong những hệ điều hành: Unix, Linux, Red Hat.
- Hiểu biết một trong các ngôn ngữ lập trình: PHP, .NET, Python, Java…
- Có kiến thức về các giải pháp bảo mật.
- Có khả năng trình bày và truyền đạt tốt.
- Ưu tiên có kinh nghiệm tư vấn hoặc triển khai các giải pháp bảo mật cho doanh nghiệp.
- Ưu tiên có những chứng chỉ bảo mật (CEH, PCSNE, NSE, CCNA/CCNP Security, CompTIA Security+,…).
- Ưu tiên có thể sử dụng tiếng anh.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_307, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #308: NHÂN VIÊN TƯ VẤN GIẢI PHÁP (PRE-SALES) (CÔNG TY FIS)
DECLARE @CId_308 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FIS');
IF @CId_308 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN TƯ VẤN GIẢI PHÁP (PRE-SALES)' AND CompanyID = @CId_308)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN TƯ VẤN GIẢI PHÁP (PRE-SALES)', N'MÔ TẢ CÔNG VIỆC:
- Tư vấn và hỗ trợ kỹ thuật cho khách hàng qua các cuộc họp, điện thoại hoặc email.
- Cung cấp chuyên môn kỹ thuật cho khách hàng trong suốt quá trình / dự án bán hàng.
- Trả lời các yêu cầu đấu thầu và đấu thầu phối hợp với các bên liên quan khác được yêu cầu.
- Chịu trách nhiệm thuyết trình, hỗ trợ Kỹ thuật bán hàng, Hóa đơn nguyên vật liệu (BOM) Phạm vi công việc (SOW).
- Tham gia nghiên cứu các giải pháp và công nghệ mới', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc có liên quan.
- Tốt nghiệp ĐH chuyên ngành Công nghệ Thông tin hoặc có liên quan.
- Có kiến thức và kinh nghiệm về thiết kế, triển khai Hạ tầng, Hệ thống và mạng máy tính.
- Có khả năng giao tiếp, trình bày tốt.
- Có khả năng sử dụng tiếng Anh tốt.
- Đam mê công nghệ, học hỏi nhanh các công nghệ mới.
- Chấp nhận sinh viên sắp tốt nghiệp hoặc vừa mới ra trường.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_308, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #309: SYSTEM ADMIN INTERN (CÔNG TY FIS)
DECLARE @CId_309 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FIS');
IF @CId_309 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SYSTEM ADMIN INTERN' AND CompanyID = @CId_309)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SYSTEM ADMIN INTERN', N'MÔ TẢ CÔNG VIỆC:
- Được đào tạo, nghiên cứu và hỗ trợ triển khai công nghệ cho các hệ thống vận hành ERP.
- Hướng dẫn triển khai, vận hành, quản trị các mảng công việc liên quan đến công nghệ system,  ảo hóa/ cloud (Hyper-V,VMWare)…
- Chuẩn bị và thực hiện tư vấn giải pháp, bao gồm thuyết trình, demo và PoC.
- Được đào tạo chuẩn bị các đề xuất giải pháp kỹ thuật cho các khách hàng.
- Được xem xét tuyển chính thức sau thực tập', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc các chuyên ngành liên quan.
- Có kiến thức hoặc kinh nghiệm liên quan đến hạ tầng công nghệ thông tin: Network, System.
- Có hiểu biết cơ bản về hệ điều hành Window, Linux, Unix.
- Đam mê và nghiên cứu công nghệ.
- Có kiến thức về vận hành máy chủ ảo.', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_309, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #310: (THỰC TẬP SINH KIỂM THỬ PHẦN MỀM) (CÔNG TY FIS)
DECLARE @CId_310 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FIS');
IF @CId_310 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'(THỰC TẬP SINH KIỂM THỬ PHẦN MỀM)' AND CompanyID = @CId_310)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'(THỰC TẬP SINH KIỂM THỬ PHẦN MỀM)', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ kiểm thử phần mềm cho các dự án.
- Hỗ trợ lập chiến lượt test, kế hoạch thực hiện test.
- Được đào tạo test plan, test design, test case.
- Lập báo cáo về tình trạng test.
- Phối hợp với các nhóm khác để hoàn thành tốt công việc.
- Sẽ trao đổi chi tiết thêm khi phỏng vấn.', N'YÊU CẦU ỨNG VIÊN:
- Đang là sinh viên năm 4 hoặc đã tốt nghiệp CĐ/ĐH chuyên ngành CNTT hoặc tương đương.
- Yêu thích và có định hướng theo tester.
- Có tính cẩn thận, tỉ mỉ, kiên nhẫn, có trách nhiệm trong công việc.
- Ưu tiên thực tập fulltime ít nhất 3 tháng', N'Hỗ trợ 3 - 5 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_310, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #311: SYSTEM ENGINEER (CÔNG TY FIS)
DECLARE @CId_311 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FIS');
IF @CId_311 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SYSTEM ENGINEER' AND CompanyID = @CId_311)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SYSTEM ENGINEER', N'MÔ TẢ CÔNG VIỆC:
- Phụ trách thiết kế và đề xuất các giải pháp hardware theo yêu cầu của khách hàng.
- Làm việc với các bộ phận khác của Công ty để hỗ trợ thiết kế và đề xuất các kiến trúc hệ thống cho các giải pháp tổng thế khác.
- Chuẩn bị và thực hiện tư vấn giải pháp, bao gồm thuyết trình, demo và PoC.
- Chuẩn bị các đề xuất giải pháp kỹ thuật cho các khách hàng.
- Hỗ trợ đội kinh doanh trong tiếp xúc với khách hàng.
- Làm việc với các bộ phận nội bộ của Công ty để đáp ứng các yêu cầu của khách hàng.
- Triển khai các giải pháp virtualization, cloud computing, M365, O365, mail Exchange…
- Hỗ trợ khắc phụ sự cố các khách hàng của trung tâm, FISx…', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp các khoa CNTT / Toán-tin / ĐTVT / … hoặc có liên quan.
- Ưu tiên có kinh nghiệm về vận hành, quản trị máy chủ ảo.
- Ưu tiên có các chứng chỉ về hệ thống của Linux, Microsoft Azure, AWS, Vmware, DELL, IBM, HP, Oracle…
- Ưu tiên các ứng viên đã từng triển khai các giải pháp Cloud Computing (Private Cloud, Hybrid Cloud).
- Có hiểu biết và có thể tự triển khai các thiết bị mạng và bảo mật cơ bản và phổ biến như Cisco, Fortinet… là lợi thế.
- Xem chi tiết từng Job tại File đính kèm.
- Bộ phận Tuyển dụng
- Address: Đường Sáng Tạo, KCX Tân Thuận, Quận 7,  HCM', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_311, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #312: LẬP TRÌNH VIÊN FRESHER (CÔNG TY HITACHI VANTARA)
DECLARE @CId_312 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY HITACHI VANTARA');
IF @CId_312 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'LẬP TRÌNH VIÊN FRESHER' AND CompanyID = @CId_312)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'LẬP TRÌNH VIÊN FRESHER', N'MÔ TẢ CÔNG VIỆC:
- Tham gia làm việc tại các dự án phần mềm quy mô lớn.
- Cùng nghiên cứu và thử thách với những nền tảng công nghệ mới.
- Thực hiện các công việc được giao của trưởng nhóm.
- Sửa chữa, khắc phục các lỗi lập trình.
- Tái cấu trúc lại các website/ ứng dụng theo yêu cầu.', N'YÊU CẦU ỨNG VIÊN:
- Yêu cầu bắt buộc
- Có kiến thức cơ bản về một trong số các ngôn ngữ lập trình: React Js, Node Js, Java/Java Script, React native, Angular Js, C/C++, Python, .Net, Android, IOS, Testing.
- Ham học hỏi và đam mê công nghệ.
- Có khả năng làm việc nhóm và giao tiếp tốt.
- Ưu tiên
- Có khả năng thuyết phục, thuyết trình, trình bày ý tưởng.
- Nắm bắt nhanh xu hướng công nghệ.
- Có kết quả học tập tốt.
- Có khả năng giao tiếp thành thạo Tiếng Anh hoặc Tiếng Nhật.
- Quyền lợi và chế độ:
- Môi trường trẻ trung, và năng động va thời gian làm việc linh hoạt thúc đẩy sự sáng tạo và phát triển.
- Cơ hội làm việc trong các dự án quốc tế lớn với các chuyên gia hang đầu trong lĩnh vực công nghệ thông tin.
- Không gian làm việc đẹp mắt, thoải mái, hiện đại.
- Du lịch hàng năm.
- Các hoạt động thề thao : tenis, bóng bàn, bóng đá, câu lạc bộ võ thuật
- Mức lương, thưởng
- Mức hấp dẫn dẫn cạnh tranh với thị trường.
- Thưởng tháng lương thứ 13.
- Thưởng theo kết quà kinh doanh của công ty.
- Được hưởng BHXH, BHYT, BHTN theo chế độ nhà nước ban hành.
- Được hưởng 15 ngày phép mỗi năm
- Cơ hội phát triển
- Tham gia và làm việc trong các dự án phần mềm với các lập trình viên chuyên nghiệp.
- Đào tạo liên tục về chuyên môn cũng như các kỹ năng mềm.
- Định hướng nghề nghiệp rõ rang và cơ hội thăng tiến.
- Cơ hội làm việc tại các nước khác trên thế giới.
- Thời gian làm việc
- Giờ làm việc: Từ 8h00 đến 17h00
- Ngày làm việc: Từ thứ 2 đến thứ 6', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_312, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #313: JAVA/ .NET FRESHER DEVELOPERS (CÔNG TY FUJINET)
DECLARE @CId_313 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'CÔNG TY FUJINET');
IF @CId_313 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'JAVA/ .NET FRESHER DEVELOPERS' AND CompanyID = @CId_313)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'JAVA/ .NET FRESHER DEVELOPERS', N'MÔ TẢ CÔNG VIỆC:
- Tham gia lập trình, kiểm thử sản phẩm với ngôn ngữ JAVA/ .NET(Web/ Winform)', N'YÊU CẦU ỨNG VIÊN:
- Không cần kinh nghiệm, sẽ được đào tạo trong quá trình thử việc.
- Lập trình với Java Web như: Java Core, JSP Servlet, Struts 1, Struts 2, Spring MVC, Spring Boot,...
- Lập trình với .NET (Web) như: ASP.NET, MVC, Entity Framework, LINQ,...
- Lập trình với .NET (Winform) như: C# .NET, VB.NET,...
- Đã làm việc với:  HTML, CSS, Javascript, JQuery, Bootstrap,...
- Đã từng làm với ít nhất một Database: SQL Server, MySQL, Oracle...
- Đọc hiểu nhanh tài liệu tiếng Anh chuyên ngành.
- Nhanh nhẹn, ham học hỏi, tinh thần trách nhiệm cao, trung thực, cẩn thận.
- Ứng viên có kiến thức sau là một lợi thế:', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_313, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #314: SOFTWARE ENGINEER (JAVA/ .NET) (Công ty AIT)
DECLARE @CId_314 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty AIT');
IF @CId_314 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'SOFTWARE ENGINEER (JAVA/ .NET)' AND CompanyID = @CId_314)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'SOFTWARE ENGINEER (JAVA/ .NET)', N'MÔ TẢ CÔNG VIỆC:
- Thiết kế hệ thống, thiết kế database, thiết kế chi tiết, thiết kế tài liệu test
- Lập trình, kiểm thử các ứng dụng Web, Winform được phát triển bằng các ngôn ngữ lập trình Java, .Net, DBMS(Oracle, SQL Server, PostgreSQL), Angular JS
- Đảm bảo tiến độ, chất lượng công việc và báo cáo cho người quản lý. Đưa ra ý kiến cải tiến và nâng cao chất lượng dự án.
- Hỗ trợ các thành viên trong đội dự án để bảo đảm tiến độ, chất lượng công việc

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Lương cao deal theo năng lực, up to 1500$
- Lương tháng 13
- Được tham gia BHXH, BHYT, BHTN đầy đủ theo quy định của nhà nước.
- Bảo hiểm, khám sức khỏe định kỳ hàng năm.
- Thưởng hiệu suất theo quý 4 lần/ năm
- Thưởng nóng khi thi đậu các chứng chỉ. (Lên đến 500 USD)
- Phụ cấp chứng chỉ kỹ thuật, chứng chỉ JLPT và TOEIC. (up to 200USD/ tháng)
- Phụ cấp xăng xe, phụ cấp đi lại
- Phụ cấp chức vụ
- Xét Tăng lương hàng năm.
- Chi trả làm thêm ngoài giờ.
- Hơn 12 ngày nghỉ/năm.
- Team building party mỗi 3 tháng, nhiều sự kiện lớn nhỏ quanh năm, du lịch hàng năm.
- Các lớp học tiếng Nhật và kỹ thuật, kỹ năng mềm được tổ chức tại công ty hoặc tại các trung tâm danh tiếng.
- Cơ hội onsite Nhật Bản từ 6 tháng đến 3 năm.
- Và nhiều phúc lợi khác từ Công Đoàn công ty.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Đại học, Cao đẳng chuyên ngành Công Nghệ Thông Tin
- Có từ 3 năm kinh nghiệm ngôn ngữ lập trình Java/ .NET
- Am hiểu về lập trình ứng dụng Web, Winform sử dụng một trong các ngôn ngữ Java, ASP.NET, VB.NET, Angular, C#
- Am hiểu về một trong các framework như JSF, Struts, .NET framework, Ionic
- Có khả năng lập trình và sử dụng thành thạo: HTML, CSS, JQuery, SQL, các cơ sở dữ liệu Oracle, PostgreSQL, SQLServer...
- Kỹ năng giao tiếp, tinh thần teamwork, tinh thần trách nhiệm cao, ham học hỏi, trung thực.
- Hoan nghênh các ứng viên đã làm việc trong công ty Nhật, có thể đi công tác Nhật.
- Hoan nghênh các ứng viên có khả năng lãnh đạo, am hiểu kiến thức về quản lý chi phí, chất lượng…​​', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_314, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #315: .Net/C#/Asp.Net/C++ Developer (Lac Viet)
DECLARE @CId_315 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Lac Viet');
IF @CId_315 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'.Net/C#/Asp.Net/C++ Developer' AND CompanyID = @CId_315)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'.Net/C#/Asp.Net/C++ Developer', N'MÔ TẢ CÔNG VIỆC:
- Tham gia một phần, hay toàn bộ quy trình phát triển dự án theo mô hình Agile.
- Tham gia xây dựng, phát triển các phần mềm quản lý trên công nghệ ASP.NET/.Net C#, .Net/C++.
- Thiết kế & viết code ứng dụng Web Application.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp ĐH/CĐ chuyên ngành CNTT (phần mềm).
- Có kiến thức về lập trình hướng đối tượng.
- Ưu tiên có ít nhất 1 năm kinh nghiệm thực tiễn phát triển phần mềm.
- Có kinh nghiệm về các công nghệ: ASP.NET/C#/.Net, MVC hoặc C++.
- Kỹ năng phát triển web: HTML5/CSS3 hoặc HTML/XHTML/XML, CSS, Bootstrap, jQuery and jQuery, ExtJS, AngularJS hoặc Openui5.
- Có kiến thức làm việc với các hệ quản trị CSDL: Datatbase MongoDB/MS SQL Server.
- Tinh thần trách nhiệm cao trong công việc.
- Tích cực, chủ động, nhiệt tình trong công việc.
- Làm việc theo đội, nhóm.
- Tinh thần hợp tác.
- THÔNG TIN KHÁC:
- Thử việc: 60 ngày.
- Thời gian làm việc: Thứ 2 đến thứ 6.
- Đồng nghiệp: Cởi mở, hòa động, sẵn sàng hỗ trợ đồng nghiệp
- Ngày nghỉ: Thứ 7, Chủ nhật', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_315, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #316: NHÂN VIÊN PHÁT TRIỂN THỊ TRƯỜNG (TELESALES) (Lac Viet)
DECLARE @CId_316 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Lac Viet');
IF @CId_316 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN PHÁT TRIỂN THỊ TRƯỜNG (TELESALES)' AND CompanyID = @CId_316)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN PHÁT TRIỂN THỊ TRƯỜNG (TELESALES)', N'MÔ TẢ CÔNG VIỆC:
- Phát triển thị trường bằng cách thực hiện các cuộc gọi tới các doanh nghiệp theo danh sách khách hàng có sẵn.
- Tìm hiểu nhu cầu và tư vấn về sản phầm phần mềm kế toán/ quản trị nguồn nhân lực/ sản phẩm phần mềm, phần cứng CNTT khác.
- Hoàn thành các chỉ tiêu được đặt ra về số lương, chất lượng các cuộc gọi theo ngày, tuần, quý, năm.
- Chịu trách nhiệm telesales trong khu vực, ngành và nhóm khách hàng được giao tương ứng.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp TC/ CĐ chuyên ngành QTKD, Kinh tế, kế toán, CNTT, ...
- Có kinh nghiệm kinh doanh hoặc tư vấn kinh doanh/ tele marketing ít nhất 6 tháng.
- Ưu tiên ứng viên tốt nghiệp ngành CNTT (phần cứng/ mạng máy tính), không cần kinh nghiệm.
- Không ngại gọi điện thoại cho khách hàng.
- Khả năng học và nhớ kiến thức về sản phẩm.
- Khả năng chịu đựng áp lực cao, thích nghi và làm việc nhóm tốt
- Đam mê kinh doanh (sales).
- Thái độ nghiêm túc trong công việc, nhiệt tình, năng động, độc lập, nhạy bén.
- Có khả năng thuyết phục và đàm phán với khách hàng.
- Tinh thần trách nhiệm cao trong công việc.
- Giao tiếp tiếng Anh cơ bản.
- THÔNG TIN KHÁC:
- Thử việc: 60 ngày.
- Thời gian làm việc: Thứ 2 đến thứ 6.
- Đồng nghiệp: Cởi mở, hòa động, sẵn sàng hỗ trợ đồng nghiệp
- Ngày nghỉ: Thứ 7, Chủ nhật
- Ngành nghề: Bán hàng/ Kinh doanh, Dịch vụ khách hàng
- Công ty: LacViet Computing Corporation', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_316, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #317: .Net/C#/Asp.Net/C++ Developer (Lac Viet)
DECLARE @CId_317 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Lac Viet');
IF @CId_317 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'.Net/C#/Asp.Net/C++ Developer' AND CompanyID = @CId_317)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'.Net/C#/Asp.Net/C++ Developer', N'MÔ TẢ CÔNG VIỆC:
- Tham gia một phần, hay toàn bộ quy trình phát triển dự án theo mô hình Agile.
- Tham gia xây dựng, phát triển các phần mềm quản lý trên công nghệ ASP.NET/.Net C#, .Net/C++.
- Thiết kế & viết code ứng dụng Web Application.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp ĐH/CĐ chuyên ngành CNTT (phần mềm).
- Có kiến thức về lập trình hướng đối tượng.
- Ưu tiên có ít nhất 1 năm kinh nghiệm thực tiễn phát triển phần mềm.
- Có kinh nghiệm về các công nghệ: ASP.NET/C#/.Net, MVC hoặc C++.
- Kỹ năng phát triển web: HTML5/CSS3 hoặc HTML/XHTML/XML, CSS, Bootstrap, jQuery and jQuery, ExtJS, AngularJS hoặc Openui5.
- Có kiến thức làm việc với các hệ quản trị CSDL: Datatbase MongoDB/MS SQL Server.
- Tinh thần trách nhiệm cao trong công việc.
- Tích cực, chủ động, nhiệt tình trong công việc.
- Làm việc theo đội, nhóm.
- Tinh thần hợp tác.
- THÔNG TIN KHÁC:
- Thử việc: 60 ngày.
- Thời gian làm việc: Thứ 2 đến thứ 6.
- Đồng nghiệp: Cởi mở, hòa động, sẵn sàng hỗ trợ đồng nghiệp
- Ngày nghỉ: Thứ 7, Chủ nhật', N'12 - 20 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_317, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #318: [Phỏng vấn Online] Tuyển Fresher Developers (.NET/ JAVA) (Doanh nghiệp Đối tác HUTECH)
DECLARE @CId_318 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Doanh nghiệp Đối tác HUTECH');
IF @CId_318 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'[Phỏng vấn Online] Tuyển Fresher Developers (.NET/ JAVA)' AND CompanyID = @CId_318)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'[Phỏng vấn Online] Tuyển Fresher Developers (.NET/ JAVA)', N'MÔ TẢ CÔNG VIỆC:
- PHỎNG VẤN ONLINE
- Nơi làm việc: Thành Phố Hồ Chí Minh
- Tham gia phân tích thiết kế hệ thống, thiết kế Database, thiết kế chi tiết
- Tham gia lập trình, kiểm thử sản phẩm với ngôn ngữ .NET - JAVA
- Làm việc với JAVA như: Java Core, Jsp Servlet, Struts 1, Struts 2, Spring MVC...
- Làm việc với .NET như: C#, VB.NET, ASP.NET, MVC, Entity Framework, LINQ..
- Cải tiến và nâng cao chất lượng dự án.
- Nghiên cứu, tìm hiểu và ứng dụng các công nghệ mới (AI, RPA, Blockchain, Big Data…)', N'YÊU CẦU ỨNG VIÊN:
- Đã lập trình với ngôn ngữ JAVA hoặc .NET và sẽ được đào tạo thêm khi tham gia dự án.
- Tốt nghiệp Đại học/Cao Đẳng hoặc trung tâm đào tạo lập trình viên (Aptech, NIIT,...) ngành Công nghệ
- thông tin.
- Thao tác tốt với HTML, CSS, JavaScript (Jquery, Ajax), Bootstrap, JSON, XML
- Đã từng làm với ít nhất một Database: SQL, MySQL, ...
- Hiểu biết về MVC Framework, ORM, OOP.
- Ưu tiên các bạn đam mê: AI, RPA, Blockchain, Công nghệ mới....
- Đọc hiểu nhanh tài liệu tiếng Anh chuyên ngành (phục vụ cho việc google search)
- Nhanh nhẹn, ham học hỏi, tinh thần trách nhiệm cao, trung thực, cẩn thận.
- Có định hướng phát triển bản thân theo tác phong làm việc Nhật Bản
- Mức lương: Thương lượng
- Quyền lợi và thu nhập:
- Thưởng lương tháng 13, xét tăng lương 6 tháng một lần, mức tăng tùy theo năng lực.
- Hàng tháng thưởng bonus dự án tùy theo năng lực, tùy theo role đảm nhận ở dự án
- Tối đa 6 tháng review lương 1 lần, kỷ thuật tốt sẽ review nhiều hơn, kỷ thuật tốt mức review cao hơn
- Học Tiếng Nhật miễn phí từ N5 đến N1 và huấn luyện bổ sung kỹ năng làm việc với các công nghệ mới.
- Cơ hội trở thành Kỹ sư cầu nối khi đạt chứng chỉ Tiếng Nhật N3++ trở lên, cơ hội onsite
- Phụ cấp chứng chỉ tiếng Nhật +$25/1 chứng chỉ (N5 => N2), N1 +$50
- Phụ cấp đi lại (phụ thuộc vào khoảng cách từ nhà đến công ty)
- Thời gian làm việc linh hoạt(tuần làm 5 ngày, giờ làm bắt đầu từ 7h00 ~ 9h00)
- Hưởng lương cao, tương xứng với năng lực và mức độ cống hiến. Thời gian thử việc tối đa 2 tháng.
- Hưởng đầy đủ các chính sách phúc lợi (bảo hiểm xã hội, bảo hiểm y tế, bảo hiểm thất nghiệp) theo luật
- Lao động. Trường hợp làm việc lâu dài ở Nhật sẽ được tuyển dụng vào chi nhánh Fujinet Japan (pháp
- nhân Nhật Bản) và áp dụng chế độ theo quy định pháp luật Nhật Bản.
- Khám sức khỏe 1 năm / lần, Du lịch Công ty 1 năm 1 lần
- Nhiều hoạt động bên lề phong phú các câu lạc bộ:
- CLB ngôn ngữ: Tiếng Nhật
- CLB văn hóa: Âm nhạc, Nhiếp ảnh, đọc sách
- CLB thể thao: Bóng đá, Cầu Lông, Võ Aikido, Yoga, ...
- HỒ SƠ', N'8 - 12 triệu', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_318, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #319: Skill tag: JAVA, .NET, VB.NET, C#, MVC (Doanh nghiệp Đối tác HUTECH)
DECLARE @CId_319 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Doanh nghiệp Đối tác HUTECH');
IF @CId_319 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Skill tag: JAVA, .NET, VB.NET, C#, MVC' AND CompanyID = @CId_319)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Skill tag: JAVA, .NET, VB.NET, C#, MVC', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phân tích thiết kế hệ thống, thiết kế Database, thiết kế chi tiết
- Tham gia lập trình, kiểm thử sản phẩm với ngôn ngữ JAVA.- NET
- Làm việc với JAVA như: Java Core, Jsp Servlet, Struts 1, Struts 2, Spring MVC...
- Làm việc với .NET như: C#, VB.NET, ASP.NET, MVC, Entity Framework, LINQ..
- Cải tiến và nâng cao chất lượng dự án.
- Nghiên cứu, tìm hiểu và ứng dụng các công nghệ mới (AI, RPA, Blockchain…)', N'YÊU CẦU ỨNG VIÊN:
- Đã lập trình với ngôn ngữ JAVA hoặc .NET và sẽ được đào tạo thêm khi tham gia dự án.
- Tốt nghiệp Đại học/Cao Đẳng hoặc trung tâm đào tạo lập trình viên (Aptech, NIIT,...) ngành Công nghệ thông tin.
- Thao tác tốt với HTML, CSS, JavaScript (Jquery, Ajax), Bootstrap, JSON, XML
- Đã từng làm với ít nhất một Database: SQL, MySQL, ...
- Hiểu biết về MVC Framework, ORM, OOP.
- Ưu tiên các bạn đam mê: AI, RPA, Blockchain, Công nghệ mới....
- Đọc hiểu nhanh tài liệu tiếng Anh chuyên ngành (phục vụ cho việc google search )
- Nhanh nhẹn, ham học hỏi, tinh thần trách nhiệm cao, trung thực, cẩn thận.
- Có định hướng phát triển bản thân theo tác phong làm việc Nhật Bản
- Mức lương: Thương lượng
- Quyền lợi và thu nhập:
- Thưởng lương tháng 13, xét tăng lương 6 tháng một lần, mức tăng tùy theo năng lực.
- Hàng tháng thưởng bonus dự án tùy theo năng lực, tùy theo role đảm nhận ở dự án
- Tối đa 6 tháng review lương 1 lần, kỷ thuật tốt sẽ review nhiều hơn, kỷ thuật tốt mức review cao hơn
- Học Tiếng Nhật miễn phí từ N5 đến N1 và huấn luyện bổ sung kỹ năng làm việc với các công nghệ mới.
- Cơ hội trở thành Kỹ sư cầu nối khi đạt chứng chỉ Tiếng Nhật N3++ trở lên, cơ hội onsite
- Phụ cấp chứng chỉ tiếng Nhật +$25/1 chứng chỉ (N5 => N2), N1 +$50
- Phụ cấp đi lại (phụ thuộc vào khoảng cách từ nhà đến công ty)
- Thời gian làm việc linh hoạt(tuần làm 5 ngày, giờ làm bắt đầu từ 7h00 ~ 9h00)
- Hưởng lương cao, tương xứng với năng lực và mức độ cống hiến. Thời gian thử việc tối đa 2 tháng.
- Hưởng đầy đủ các chính sách phúc lợi (bảo hiểm xã hội, bảo hiểm y tế, bảo hiểm thất nghiệp) theo luật Lao động. Trường hợp làm việc lâu dài ở Nhật sẽ được tuyển dụng vào chi nhánh Fujinet Japan (pháp nhân Nhật Bản) và áp dụng chế độ theo quy định pháp luật Nhật Bản.
- Khám sức khỏe 1 năm / lần, Du lịch Công ty 1 năm 1 lần
- Nhiều hoạt động bên lề phong phú các câu lạc bộ:
- CLB ngôn ngữ: Tiếng Nhật
- CLB văn hóa: Âm nhạc, Nhiếp ảnh, đọc sách
- CLB thể thao: Bóng đá, Cầu Lông, Võ Aikido, Yoga, ...
- HỒ SƠ', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_319, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #320: Skill tag: Java, .NET, Web (Cty Fujinet)
DECLARE @CId_320 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Cty Fujinet');
IF @CId_320 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Skill tag: Java, .NET, Web' AND CompanyID = @CId_320)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Skill tag: Java, .NET, Web', N'MÔ TẢ CÔNG VIỆC:
- Tham gia phân tích thiết kế hệ thống, thiết kế Database, thiết kế chi tiết
- Tham gia lập trình, kiểm thử sản phẩm Web Application (Java - .NET)
- Làm việc với Java Web như: Java Core, Jsp Servlet, Struts 1, Struts 2, Spring MVC...
- Làm việc với ASP.NET – MVC – AngularJS...
- Cải tiến và nâng cao chất lượng dự án.', N'YÊU CẦU ỨNG VIÊN:
- Không cần kinh nghiệm thực tế, thích lập trình Web Application là được đào tạo thêm.
- Tốt nghiệp Đại học/Cao Đẳng hoặc trung tâm đào tạo lập trình viên (Aptech, NIIT,...) ngành Công nghệ thông tin.
- Đã học lập trình căn bản với Java Web / ASP với HTML, CSS, JQuery, SQL, MySQL, ...
- Ưu tiên các bạn đam mê: IoT, AI, Big Data, Công nghệ mới....
- Đọc hiểu nhanh tài liệu tiếng Anh chuyên ngành (phục vụ cho việc google search )
- Nhanh nhẹn, ham học hỏi, tinh thần trách nhiệm cao, trung thực, cẩn thận.
- Có định hướng phát triển bản thân theo tác phong làm việc Nhật Bản
- Mức lương: Thương lượng
- Quyền lợi và thu nhập:
- Thưởng lương tháng 13, xét tăng lương 6 tháng một lần, mức tăng tùy theo năng lực.
- Hàng tháng thưởng bonus dự án tùy theo năng lực, tùy theo role đảm nhận ở dự án
- Tối đa 6 tháng review lương 1 lần, kỷ thuật tốt sẽ review nhiều hơn, kỷ thuật tốt mức review cao hơn
- Học Tiếng Nhật miễn phí từ N5 đến N1 và huấn luyện bổ sung kỹ năng làm việc với các công nghệ mới.
- Cơ hội trở thành Kỹ sư cầu nối khi đạt chứng chỉ Tiếng Nhật N3++ trở lên, cơ hội onsite
- Phụ cấp chứng chỉ tiếng Nhật +$25/1 chứng chỉ (N5 => N2), N1 +$50
- Phụ cấp đi lại (phụ thuộc vào khoảng cách từ nhà đến công ty)
- Thời gian làm việc linh hoạt(tuần làm 5 ngày, giờ làm bắt đầu từ 7h00 ~ 9h00)
- Hưởng lương cao, tương xứng với năng lực và mức độ cống hiến. Thời gian thử việc tối đa 2 tháng.
- Hưởng đầy đủ các chính sách phúc lợi (bảo hiểm xã hội, bảo hiểm y tế, bảo hiểm thất nghiệp) theo luật Lao động. Trường hợp làm việc lâu dài ở Nhật sẽ được tuyển dụng vào chi nhánh Fujinet Japan (pháp nhân Nhật Bản) và áp dụng chế độ theo quy định pháp luật Nhật Bản.
- Khám sức khỏe 1 năm / lần, Du lịch Công ty 1 năm 1 lần
- Nhiều hoạt động bên lề phong phú các câu lạc bộ:
- CLB ngôn ngữ: Tiếng Nhật, Tiếng Anh
- CLB văn hóa: Âm nhạc, Nhiếp ảnh, đọc sách
- CLB thể thao: Bóng đá, Cầu Lông, Võ Aikido, Yoga, ...
- HỒ SƠ', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_320, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #321: LẬP TRÌNH VIÊN FRONT-END (Alive Viet Nam)
DECLARE @CId_321 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Alive Viet Nam');
IF @CId_321 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'LẬP TRÌNH VIÊN FRONT-END' AND CompanyID = @CId_321)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'LẬP TRÌNH VIÊN FRONT-END', N'MÔ TẢ CÔNG VIỆC:
- Sử dụng HTML, CSS, Javascript/Jquery để lập trình website
- Lập trình CMS bằng Wordpress
- Chỉnh sửa, nâng cấp website', N'YÊU CẦU ỨNG VIÊN:
- 1-2 năm kinh nghiệm lập trình front-end
- Có kinh nghiệm sử dụng Responsive Web Design
- Kiến thức căn bản về Photoshop, Illustrator
- Khả năng hoàn thành công việc đúng hạn, làm việc đúng giờ
- Ứng viên có thêm những kỹ năng sau là lợi thế:
- Kinh nghiệm sử dụng CSS frame work (Twitter Bootstrap, foundation, Material Design Lite etc…)
- Kinh nghiệm sử dụng Sass, Git
- Ý muốn làm việc với khách hàng nước ngoài
- Phúc lợi công ty
- Kinh nghiệm làm việc với khách hàng Nhật Bản, bạn sẽ có kinh nghiệm học hỏi các kỹ năng lập trình cho các sản phẩm chất lượng cao.
- Môi trường làm việc hiện đại sử dụng máy Mac
- Bảo hiểm xã hội đóng đầy đủ
- Bảo hiểm sức khỏe PVI Care
- Khám sức khỏe định kỳ hàng năm
- Phụ cấp ăn trưa, quà mừng sinh nhật
- Hoạt động nhóm
- Du lịch công ty
- Parties: Tiệc Giáng Sinh; Tiệc tất niên
- Chế độ tăng lương 2 lần một năm
- (Chỉ liên hệ phỏng vấn những ứng viên tiềm năng)', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_321, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #322: CỘNG TÁC VIÊN TRIỂN KHAI (Công ty CP DMSPro tuyển cộng tác viên)
DECLARE @CId_322 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Công ty CP DMSPro tuyển cộng tác viên');
IF @CId_322 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'CỘNG TÁC VIÊN TRIỂN KHAI' AND CompanyID = @CId_322)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'CỘNG TÁC VIÊN TRIỂN KHAI', N'MÔ TẢ CÔNG VIỆC:
-  Làm việc với vai trò Nhân viên tư vấn và triển khai phần mềm, đào tạo hướng dẫn sử dụng hệ
- thống DMS (Distribution Management System) cho các khách hàng lớn như: TH TRUE MILK, TÂN
- HIỆP PHÁT, SAM SUNG, MỘC CHÂU MILK, DƯỢC NHẤT NHẤT, URC, BIDERSOFT, LIÊN Á,
- MAYORA,....
-  Hướng dẫn sử dụng phần mềm cho doanh nghiệp
-  Tư vấn nghiệp vụ quy trình sử dụng phần mềm cho doanh nghiệp
-  Báo cáo kết quả công việc, tiến độ triển khai hằng ngày cho BAN DỰ ÁN

QUYỀN LỢI ĐƯỢC HƯỞNG:
-  Có cơ hội được đào tạo phát triển thành chuyên viên phân tích hiệu quả kinh doanh, chuyên viên
- tư vấn triển khai hệ thống quản lý phân phối.
-  Có cơ hội đi du lịch tìm hiểu văn hóa các tỉnh trong và ngoài nước.
-  Được đào tạo nghiệp vụ từ 2-4 tuần trước khi tham gia vào dự án chính thức.
-  Thu nhập hấp dẫn, tương xứng với vị trí và đóng góp của bạn. Được hưởng chế độ công tác phí
- hợp lý khi đi công tác.
-  Cơ hội tiếp xúc và làm việc với các đối tác doanh nghiệp lớn trong nước. Hiểu được cách áp dụng
- công nghệ vào quy trình quản lý phân phối trong các doanh nghiệp.
-  Đối với các ứng viên có năng lực, công ty sẽ hợp đồng dài hạn khi dự án triển khai kết thúc.', N'YÊU CẦU ỨNG VIÊN:
-  Tốt nghiệp từ cao đẳng trở lên
-  Biết sử dụng Microsoft Office
-  Có khả năng giao tiếp.
-  Có khả năng tư duy logic.
-  Ưu tiên cho sinh viên mới ra trường.
-  Lương từ 5 triệu – 7 triệu.
- Liên hệ', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_322, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #323: NHÂN VIÊN KINH DOANH (Cty Mitek)
DECLARE @CId_323 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Cty Mitek');
IF @CId_323 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'NHÂN VIÊN KINH DOANH' AND CompanyID = @CId_323)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'NHÂN VIÊN KINH DOANH', N'MÔ TẢ CÔNG VIỆC:
- Tư vấn giải pháp chăm sóc khách hàng cho doanh nghiệp
- Kinh doanh hệ thống tổng đài ảo nội bộ ( call center )
- Kinh doanh các thiết bị phần mềm, phần cứng CNTT, Viễn Thông
- Lập mục tiêu, kế hoạch và báo cáo bán hàng theo từng tuần, tháng, quý.

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Thời gian làm việc: 5 ngày/tuần (Thứ 2- Thứ 6)
- Mức lương  từ 8 triệu đến 20 triệu/tháng.
- Nghỉ phép: 12 ngày/ năm.
- Lương tháng thứ 13.
- BHYT, BHXH, KPCĐ theo quy định của Bộ luật lao động và tình hình phát triển của công ty.
- Summer trip hàng năm.
- Được hưởng các chính sách đãi ngộ xứng đáng, phù hợp với năng lực và kinh nghiệm.
- Môi trường chuyên nghiệp, cơ hội thăng tiến.
- Các quyền lợi đặc biệt khác theo quy định của công ty.', N'YÊU CẦU ỨNG VIÊN:
- Yêu thích công việc kinh doanh, bán hàng, tư vấn chăm sóc khách hàng.
- Cầu tiến, thái độ làm việc nghiệm túc, trách nhiệm.
- Nhanh nhẹn, sáng tạo, xử lý tình huống tốt.
- Có khả năng giao tiếp ứng xử tốt và xây dựng được mối quan hệ, tạo thiện cảm với khách hàng. Có chí tiến thủ, không ngại khó khăn và chịu được áp lực công việc.
- Ứng viên năng động, tự tin, giao tiếp tốt
- Thành thạo Word, Exel, Power point.
- (Ưu tiên ứng viên giao tiếp tốt bằng tiếng anh).', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_323, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #324: Cấp bậc: Nhân viên (Cty Tnhh Phan Mem Nhan Hoa Cn Tphcm)
DECLARE @CId_324 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Cty Tnhh Phan Mem Nhan Hoa Cn Tphcm');
IF @CId_324 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Cấp bậc: Nhân viên' AND CompanyID = @CId_324)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Cấp bậc: Nhân viên', N'MÔ TẢ CÔNG VIỆC:
- Hỗ trợ tìm kiếm và tư vấn cho các khách hàng có nhu cầu về Thiết Kế Web
- Tư vấn các sản phẩm – dịch vụ của công ty đến các đối tượng khách hàng hiện có và tiềm năng.
- Khai thác những thông tin trên internet và các mối quan hệ xã hội phục vụ cho công việc kinh doanh
- Hỗ trợ xây dựng chiến lược phát triển kinh doanh
- Báo cáo công việc lên trưởng phòng
- Các công việc khác có liên quan theo yêu cầu công ty

QUYỀN LỢI ĐƯỢC HƯỞNG:
- Bảo hiểm theo quy định
- Du Lịch
- Phụ cấp
- Thưởng
- Chăm sóc sức khỏe
- Đào tạo
- Chế độ nghỉ phép
- Công ty thực hiện đầy đủ các quyền lợi theo đúng luật lao động Việt Nam hiện hành (BHXH, BHYT....).
- Công ty có chế độ đãi ngộ tốt với từng nhân viên.', N'YÊU CẦU ỨNG VIÊN:
- Tốt nghiệp Trung cấp, Cao đẳng, Đại học các ngành Kinh tế, Thương mại, Quản trị kinh doanh, Marketing hoặc các ngành có liên quan đến Công nghệ thông tin
- Kinh nghiệm: 1 năm. Hoặc chưa có kinh nghiệm sẽ được đào tạo
- Có khả năng nắm bắt công việc nhanh, chịu được áp lực công việc cao.
- Ưu tiên ứng viên có kinh nghiệm bán hàng, tư vấn khách hàng, kinh doanh, đặc biệt trong ngành Thiết Kế Web – Domain – Hosting và am hiểu thị trường Máy chủ server
- Có trách nhiệm công viêc cao, nhiệt tình, năng động, sáng tạo, giao tiếp tốt.
- Có hiểu biết nhất định về máy tính và công nghệ thông tin.
- Khai thác tốt những thông tin trên internet và các mối quan hệ xã hội
- Có hiểu biết nhất định về máy tính và công nghệ thông tin.
- Ham học hỏi, cầu tiến trong công việc..
- THÔNG TIN KHÁC
- Thời gian làm việc: THỨ 2 – THỨ 7: sáng 8h-12h, chiều 13h30-17h30
- Cơ hội huấn luyện: • Được đào tạo các kỹ năng cần thiết theo yêu cầu công việc.
- Đồng nghiệp: • Môi trường làm việc thoải mái, chuyên nghiệp, lâu dài, và có khả năng thăng tiến cao.
- Ngày nghỉ: • Phép năm và ngày lễ tết theo quy định của luật lao động', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_324, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

-- Job #325: Lập Trình Viên Mobile (Android + iOS + Windows Phone) (Doanh nghiệp Đối tác HUTECH)
DECLARE @CId_325 INT = (SELECT TOP 1 CompanyID FROM Companies WHERE Name = N'Doanh nghiệp Đối tác HUTECH');
IF @CId_325 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Jobs WHERE Title = N'Lập Trình Viên Mobile (Android + iOS + Windows Phone)' AND CompanyID = @CId_325)
BEGIN
    INSERT INTO Jobs (RecruiterID, Title, Description, Requirements, Salary, Deadline, CreatedAt, CompanyID, Location, Status)
    VALUES (@RecruiterID, N'Lập Trình Viên Mobile (Android + iOS + Windows Phone)', N'MÔ TẢ CÔNG VIỆC:
- Software design
- Software development', N'YÊU CẦU ỨNG VIÊN:
- Các ứng viên cần đáp ứng tất cả các yêu cầu dưới đây:
- Về công nghệ:
- Nắm vững kiến thức về lập trình hướng đối tượng và kiến thức lập trình căn bản
- Nắm vững kiến thức lập trình trên nền tảng android hoặc ios
- Sử dụng thành thạo các tool và framework liên quan: Xcode, iOS SDK, UI Kit, Cocoa, Pod hoặc các công cụ cho lập trình android: Eclipse, Android SDK.
- Có kiến thức về SqlLite và sử dụng thành thạo SQL databases
- Có kinh nghiệm lập trình giao tiếp giữa mobile với server qua các giao thức TCP/IP, Websocket, WebService và JSON/XML
- Có kỹ năng làm việc với mã nguồn mở trên android và ios.
- Có kinh nghiệm với các hệ thống code version khác nhau, chẳng hạn như Subversion hoặc git
- Đã từng làm ra các sản phẩm ứng dụng iOS hoặc Android, Windowphone hoàn thiện.
- Các yếu tố khác:
- Là người có khả năng tư duy tốt, học hỏi kỹ thuật mới nhanh, có chí hướng, sẵn sàng đối mặt với các thử thách của công việc.
- Biết tiếng anh giao tiếp
- Kỹ năng làm việc độc lập và theo nhóm, làm việc trong môi trường áp lực cao
- Có tinh thần trách nhiệm cao với công việc, năng động, nhiệt tình, sáng tạo.
- Có ý thức tuân thủ quy trình, làm việc chủ động không cần giám sát.', N'Thỏa thuận', DATEADD(month, 3, GETDATE()), GETDATE(), @CId_325, N'TP. Hồ Chí Minh, Việt Nam', 1);
END

PRINT N'==> ĐÃ HOÀN TẤT SEEDING 325 VIỆC LÀM & CÔNG TY THỰC TẾ THÀNH CÔNG!';
GO
