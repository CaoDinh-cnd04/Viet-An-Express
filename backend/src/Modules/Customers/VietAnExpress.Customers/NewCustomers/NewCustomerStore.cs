using Microsoft.EntityFrameworkCore;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Customers.Shared;

namespace VietAnExpress.Customers.NewCustomers;

/// <summary>
/// Ghi dòng dbo.TCustomer cho khách mới (<see cref="NewCustomerRules"/>). SQL trực tiếp vì model TCustomer của portal chỉ map vài cột,
/// còn bảng có cột NOT NULL không mặc định (RegionID, Tiem_Nang_ID, KH_Cong_Ty, Total_*) — điền như dữ liệu CMS đang có.
/// Chỉ đụng dòng khách mới (Status trống): CS đã lưu hồ sơ ở CMS thì portal không ghi nữa.
/// 26/11/2026 người dùng chốt: không ghi CustomerSource; in bill chỉ ghi tên (CustomerName) + số điện thoại (Tel) — cột khác nhân viên làm ở CMS.
/// 02/12/2026 thêm địa chỉ người gửi (Address1). 03/12/2026: số điện thoại ghi cột Phone (CMS hiện cột này, trước ghi Tel nên CMS trống),
/// thêm Email và MST / CCCD (TaxCode) nếu có điền.
/// </summary>
internal sealed class NewCustomerStore(CustomersDbContext db)
{
    /// <summary>
    /// Tạo khách mới (Staff_ID = Reg_ID = nhân viên đang làm, để trong phạm vi của họ). Từ 08/12/2026 web chỉ gọi lúc lưu nháp / in / gán
    /// đầu tiên ("khách mới chưa lưu") nên luôn tạo dòng mới — CustomerID đúng thứ tự tạo khách; bỏ dùng lại dòng trống cũ của nhân viên
    /// (dòng tạo từ 17/11 dùng ngày 08/12 thì ID đứng trước khách tạo sau).
    /// </summary>
    public async Task<long> CreateAsync(int staffId, CancellationToken ct)
    {
        // Máy chủ có trigger trên TCustomer: OUTPUT phải kèm INTO, không thì SQL Server báo lỗi 334.
        // Nguồn khách, loại khách… không điền — CS đặt ở CMS khi hoàn thiện khách (người dùng chốt 20/11, 26/11/2026).
        // Công nợ (CongNo) mặc định "0" = Thu trước (17/12/2026); CS đổi kỳ công nợ ở CMS.
        var created = await db.Database.SqlQuery<long>($"""
            SET NOCOUNT ON;
            DECLARE @Created TABLE ([Value] bigint NOT NULL);
            INSERT INTO [dbo].[TCustomer]
                ([Staff_ID], [Reg_ID], [RegDate], [Modify_ID], [Modify_Date],
                 [RegionID], [Tiem_Nang_ID], [KH_Cong_Ty], [Total_Contract], [Total_Payment], [CongNo])
            OUTPUT INSERTED.[CustomerID] INTO @Created ([Value])
            VALUES ({staffId}, {staffId}, GETDATE(), {staffId}, GETDATE(), 1, 0, 0, 0, 0, N'0');
            SELECT [Value] FROM @Created;
            """).ToListAsync(ct);
        return created[0];
    }

    /// <summary>In bill → tên người gửi (CustomerName + InvoiceCustomerName — ô "Tên invoice" CMS) + số điện thoại (Tel — ô "Điện thoại" CMS; vẫn ghi Phone vì PM tìm khách theo Phone) + địa chỉ (Address1) + Email + MST / CCCD (TaxCode) vào hồ sơ khách mới. Ô trống giữ giá trị cũ.
    /// Trả tên khách đã ghi (trùng khách khác thì kèm số điện thoại che — <see cref="NewCustomerRules.NameCandidates"/>); null = không ghi tên / không còn là khách mới.</summary>
    public async Task<string?> FillAsync(long customerId, NewCustomerInfo info, int modifiedBy, CancellationToken ct)
    {
        var v = NewCustomerRules.Clean(info);
        // Mã khách: chỉ điền khi ô đang trống — CS đã sửa mã thì giữ nguyên.
        string? code = null;
        string? name = null;
        if (v.CompanyName is not null)
        {
            foreach (var candidate in NewCustomerRules.CodeCandidates(v.CompanyName, v.Phone, customerId))
            {
                code = candidate;
                if (!await db.Customers.AnyAsync(c => c.Code == candidate && c.Id != customerId, ct)) break;
            }
            foreach (var candidate in NewCustomerRules.NameCandidates(v.CompanyName, v.Phone, customerId))
            {
                name = candidate;
                if (!await db.Customers.AnyAsync(c => c.CompanyName == candidate && c.Id != customerId, ct)) break;
            }
        }
        var rows = await db.Database.ExecuteSqlAsync($"""
            UPDATE [dbo].[TCustomer] SET
                [CustomerCode] = COALESCE(NULLIF(LTRIM(RTRIM([CustomerCode])), N''), {code}),
                [CustomerName] = COALESCE({name}, [CustomerName]),
                [InvoiceCustomerName] = COALESCE({name}, [InvoiceCustomerName]),
                [Tel] = COALESCE({v.Phone}, [Tel]),
                [Phone] = COALESCE({v.Phone}, [Phone]),
                [Address1] = COALESCE({v.Address}, [Address1]),
                [Email] = COALESCE({v.Email}, [Email]),
                [TaxCode] = COALESCE({v.TaxCode}, [TaxCode]),
                [Modify_ID] = {modifiedBy}, [Modify_Date] = GETDATE()
            WHERE [CustomerID] = {customerId} AND [Status] IS NULL
            """, ct);
        return rows > 0 ? name : null;
    }

    /// <summary>Gán loại khách (TCustomer.CustomerTypeID) cho khách mới — chỉ 1 lần, sửa thì CS làm ở CMS. false = đã có loại / không còn là khách mới.</summary>
    public async Task<bool> SetTypeAsync(long customerId, int typeId, int modifiedBy, CancellationToken ct)
    {
        var rows = await db.Database.ExecuteSqlAsync($"""
            UPDATE [dbo].[TCustomer] SET [CustomerTypeID] = {typeId}, [Modify_ID] = {modifiedBy}, [Modify_Date] = GETDATE()
            WHERE [CustomerID] = {customerId} AND [Status] IS NULL AND [CustomerTypeID] IS NULL
            """, ct);
        return rows > 0;
    }

    /// <summary>Gán nhân viên phụ trách (TCustomer.Staff_ID) cho khách mới. false = không còn là khách mới / không có khách.</summary>
    public async Task<bool> AssignManagerAsync(long customerId, int managerId, int modifiedBy, CancellationToken ct)
    {
        var rows = await db.Database.ExecuteSqlAsync($"""
            UPDATE [dbo].[TCustomer] SET [Staff_ID] = {managerId}, [Modify_ID] = {modifiedBy}, [Modify_Date] = GETDATE()
            WHERE [CustomerID] = {customerId} AND [Status] IS NULL
            """, ct);
        return rows > 0;
    }
}
