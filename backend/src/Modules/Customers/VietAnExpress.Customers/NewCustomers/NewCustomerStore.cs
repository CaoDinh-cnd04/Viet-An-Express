using Microsoft.EntityFrameworkCore;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Customers.Shared;

namespace VietAnExpress.Customers.NewCustomers;

/// <summary>
/// Ghi dòng dbo.TCustomer cho khách mới (<see cref="NewCustomerRules"/>). SQL trực tiếp vì model TCustomer của portal chỉ map vài cột,
/// còn bảng có cột NOT NULL không mặc định (RegionID, Tiem_Nang_ID, KH_Cong_Ty, Total_*) — điền như dữ liệu CMS đang có.
/// Chỉ đụng dòng chưa có mã khách: CS đã đặt mã ở CMS thì portal không ghi nữa.
/// 26/11/2026 người dùng chốt: không ghi CustomerSource; in bill chỉ ghi tên (CustomerName) + số điện thoại (Tel) — cột khác nhân viên làm ở CMS.
/// 02/12/2026 thêm địa chỉ người gửi (Address1).
/// </summary>
internal sealed class NewCustomerStore(CustomersDbContext db)
{
    /// <summary>
    /// Tạo khách mới (Staff_ID = Reg_ID = nhân viên đang làm, để trong phạm vi của họ). Nhân viên đã có khách mới chưa điền tên
    /// và chưa có đơn nào (kể cả nháp — từ 23/11/2026 lưu nháp không ghi tên vào hồ sơ) thì dùng lại dòng đó — không đẻ dòng rác.
    /// </summary>
    public async Task<long> CreateAsync(int staffId, CancellationToken ct)
    {
        var unused = await db.Database.SqlQuery<long>($"""
            SELECT TOP 1 [CustomerID] AS [Value] FROM [dbo].[TCustomer]
            WHERE ([CustomerCode] IS NULL OR LTRIM(RTRIM([CustomerCode])) = N'') AND [Staff_ID] = {staffId} AND [Reg_ID] = {staffId}
              AND ([CustomerName] IS NULL OR LTRIM(RTRIM([CustomerName])) = N'')
              AND NOT EXISTS (SELECT 1 FROM [dbo].[MaVanDon] m WHERE m.[CustomerID] = [TCustomer].[CustomerID])
            ORDER BY [CustomerID] DESC
            """).ToListAsync(ct);
        if (unused.Count > 0) return unused[0];

        // Máy chủ có trigger trên TCustomer: OUTPUT phải kèm INTO, không thì SQL Server báo lỗi 334.
        // Nguồn khách, công nợ (CongNo), loại khách… không điền — CS đặt ở CMS khi hoàn thiện khách (người dùng chốt 20/11, 26/11/2026).
        var created = await db.Database.SqlQuery<long>($"""
            SET NOCOUNT ON;
            DECLARE @Created TABLE ([Value] bigint NOT NULL);
            INSERT INTO [dbo].[TCustomer]
                ([Staff_ID], [Reg_ID], [RegDate], [Modify_ID], [Modify_Date],
                 [RegionID], [Tiem_Nang_ID], [KH_Cong_Ty], [Total_Contract], [Total_Payment])
            OUTPUT INSERTED.[CustomerID] INTO @Created ([Value])
            VALUES ({staffId}, {staffId}, GETDATE(), {staffId}, GETDATE(), 1, 0, 0, 0, 0);
            SELECT [Value] FROM @Created;
            """).ToListAsync(ct);
        return created[0];
    }

    /// <summary>In bill → tên người gửi (CustomerName) + số điện thoại (Tel) + địa chỉ (Address1) vào hồ sơ khách mới. Ô trống giữ giá trị cũ. false = không còn là khách mới.</summary>
    public async Task<bool> FillAsync(long customerId, NewCustomerInfo info, int modifiedBy, CancellationToken ct)
    {
        var v = NewCustomerRules.Clean(info);
        var rows = await db.Database.ExecuteSqlAsync($"""
            UPDATE [dbo].[TCustomer] SET
                [CustomerName] = COALESCE({v.CompanyName}, [CustomerName]),
                [Tel] = COALESCE({v.Phone}, [Tel]),
                [Address1] = COALESCE({v.Address}, [Address1]),
                [Modify_ID] = {modifiedBy}, [Modify_Date] = GETDATE()
            WHERE [CustomerID] = {customerId} AND ([CustomerCode] IS NULL OR LTRIM(RTRIM([CustomerCode])) = N'')
            """, ct);
        return rows > 0;
    }

    /// <summary>Gán nhân viên phụ trách (TCustomer.Staff_ID) cho khách mới. false = không còn là khách mới / không có khách.</summary>
    public async Task<bool> AssignManagerAsync(long customerId, int managerId, int modifiedBy, CancellationToken ct)
    {
        var rows = await db.Database.ExecuteSqlAsync($"""
            UPDATE [dbo].[TCustomer] SET [Staff_ID] = {managerId}, [Modify_ID] = {modifiedBy}, [Modify_Date] = GETDATE()
            WHERE [CustomerID] = {customerId} AND ([CustomerCode] IS NULL OR LTRIM(RTRIM([CustomerCode])) = N'')
            """, ct);
        return rows > 0;
    }
}
