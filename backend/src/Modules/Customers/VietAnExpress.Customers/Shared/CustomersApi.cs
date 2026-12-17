using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Customers.NewCustomers;
using VietAnExpress.Customers.Profiles;
using VietAnExpress.Customers.VietAnUsers;
using VietAnExpress.SharedKernel.Application;

namespace VietAnExpress.Customers.Shared;

internal sealed class CustomersApi(CustomersDbContext db, NewCustomerStore newCustomers, NewCustomerAssignments assignments, ILogger<CustomersApi> logger,
    TimeProvider clock)
    : ICustomersApi
{
    public async Task<CustomerSummary?> GetByIdAsync(long customerId, CancellationToken cancellationToken = default)
    {
        var c = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == customerId, cancellationToken);
        if (c is null) return null;
        var summary = (await ToSummariesAsync([c], cancellationToken))[0];
        if (!summary.IsNew) return summary;
        // Khách mới: kèm người đang phụ trách (hiện cạnh nút gán ở trang tạo đơn). Chưa gán mà người đứng tên không phải sale
        // → phải gán NV kinh doanh trước khi cấp bill.
        var manager = summary.ManagerPending ? null : await GetAccountManagerAsync(c.Id, cancellationToken);
        return summary with
        {
            ManagerId = manager?.Id,
            ManagerName = manager?.FullName,
            SalesPending = summary.ManagerPending
        };
    }

    public async Task<CustomerSummary?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var value = code.Trim();
        if (value.Length == 0) return null;
        // Cột CustomerCode theo collation mặc định (không phân biệt hoa thường).
        var c = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Code == value, cancellationToken);
        return c is null ? null : ToSummary(c);
    }

    /// <summary>Như <see cref="ToSummary"/>, khách mới do sale tạo coi như đã gán cho chính sale đó (03/12/2026) — CS không cần gán nữa.</summary>
    private async Task<IReadOnlyList<CustomerSummary>> ToSummariesAsync(IReadOnlyList<LegacyCustomer> rows, CancellationToken ct)
    {
        var summaries = rows.Select(ToSummary).ToList();
        var owners = rows.Where((_, i) => summaries[i].ManagerPending).Select(c => c.AccountManagerId).Distinct().ToList();
        if (owners.Count == 0) return summaries;
        var roles = await RoleNamesAsync(owners, ct);
        return summaries.Select((s, i) => s with
        {
            ManagerPending = NewCustomerRules.SalesPending(s.ManagerPending, roles.GetValueOrDefault(rows[i].AccountManagerId) ?? [])
        }).ToList();
    }

    public async Task<IReadOnlyList<CustomerSummary>> GetByIdsAsync(IReadOnlyCollection<long> customerIds, CancellationToken cancellationToken = default)
    {
        var result = new List<CustomerSummary>(customerIds.Count);
        // Chia lô: SQL Server giới hạn ~2100 tham số mỗi câu lệnh.
        foreach (var chunk in customerIds.Distinct().Chunk(1000))
        {
            var rows = await db.Customers.AsNoTracking().Where(x => chunk.Contains(x.Id)).ToListAsync(cancellationToken);
            result.AddRange(await ToSummariesAsync(rows, cancellationToken));
        }
        return result;
    }

    public async Task<AccountManager?> GetAccountManagerAsync(long customerId, CancellationToken cancellationToken = default) =>
        (await GetAccountManagersAsync([customerId], cancellationToken)).GetValueOrDefault(customerId);

    public async Task<IReadOnlyDictionary<long, AccountManager>> GetAccountManagersAsync(IReadOnlyCollection<long> customerIds,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<long, AccountManager>();
        foreach (var chunk in customerIds.Distinct().Chunk(1000))
        {
            var rows = await db.Customers.AsNoTracking()
                .Where(c => chunk.Contains(c.Id) && c.AccountManagerId > 0)
                .Join(db.VietAnUsers.AsNoTracking(), c => c.AccountManagerId, u => u.Id, (c, u) => new { c.Id, User = u })
                .ToListAsync(cancellationToken);
            foreach (var row in rows)
                if (ToAccountManager(row.User) is { } manager) result[row.Id] = manager;
        }
        return result;
    }

    public async Task<IReadOnlyList<long>> GetCustomerIdsOfManagerAsync(int managerId, CancellationToken cancellationToken = default) =>
        managerId <= 0 ? [] : await db.Customers.AsNoTracking().Where(await ScopeOfAsync(managerId, cancellationToken)).Select(c => c.Id).ToListAsync(cancellationToken);

    /// <summary>Phạm vi khách theo vai trò của nhân viên: CS gồm cả SubTer, sale / vai trò khác chỉ Staff_ID.</summary>
    private async Task<System.Linq.Expressions.Expression<Func<LegacyCustomer, bool>>> ScopeOfAsync(int staffId, CancellationToken ct) =>
        CustomerScope.OfStaff(staffId, VietAnRoles.UsesSubTer((await RoleNamesAsync([staffId], ct)).GetValueOrDefault(staffId) ?? []));

    public async Task<bool> IsCustomerOfStaffAsync(long customerId, int staffId, CancellationToken cancellationToken = default) =>
        staffId > 0 && await db.Customers.AsNoTracking().Where(c => c.Id == customerId).AnyAsync(await ScopeOfAsync(staffId, cancellationToken), cancellationToken);

    public async Task<IReadOnlyList<VietAnUserLogin>> FindVietAnUsersAsync(string userName, CancellationToken cancellationToken = default)
    {
        var name = userName.Trim();
        if (name.Length == 0) return [];
        var rows = await db.VietAnUsers.AsNoTracking().Where(u => u.UserName == name).ToListAsync(cancellationToken);
        var roles = await RoleNamesAsync([.. rows.Select(u => u.Id)], cancellationToken);
        var logins = rows.Select(u => ToLogin(u, roles.GetValueOrDefault(u.Id) ?? [], VietnamTime.Now(clock))).OfType<VietAnUserLogin>().ToList();
        // Có dòng USERS mà không đăng nhập được → ghi lý do (không ghi mật khẩu) để tra trên máy chủ.
        if (logins.Count == 0)
            logger.LogWarning("USERS '{UserName}': {Rows}", name, rows.Count == 0 ? "không có dòng nào" : string.Join("; ", rows.Select(u =>
                $"ID {u.Id} DELETED={u.Deleted} STATUS='{u.Status}' USER_PASSWORD {(string.IsNullOrEmpty(u.Password) ? "trống" : "có")}")));
        return logins;
    }

    public async Task<VietAnUserLogin?> GetVietAnUserAsync(int userId, CancellationToken cancellationToken = default) =>
        ToLogin(await db.VietAnUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken),
            (await RoleNamesAsync([userId], cancellationToken)).GetValueOrDefault(userId) ?? [], VietnamTime.Now(clock));

    public async Task<bool> SetVietAnUserEmailAsync(int userId, string email, CancellationToken cancellationToken = default)
    {
        var current = await db.VietAnUsers.AsNoTracking().Where(u => u.Id == userId).Select(u => new { u.Email }).FirstOrDefaultAsync(cancellationToken);
        // Đã có email dạng hợp lệ (CMS / quản trị đã điền) thì giữ nguyên — chỉ điền chỗ trống / chữ rác.
        if (current is null || HasEmail(current.Email)) return false;
        // Chỉ cột EMAIL1; UPDATE thường (không OUTPUT) nên chạy được cả khi USERS có trigger trên máy chủ.
        return await db.Database.ExecuteSqlAsync($"UPDATE dbo.USERS SET EMAIL1 = {email} WHERE ID = {userId}", cancellationToken) > 0;
    }

    /// <summary>Cùng quy tắc với bước gửi OTP (VietAnOtp.ValidEmail): địa chỉ đầu tiên có dạng email.</summary>
    private static bool HasEmail(string? value) =>
        value?.Split([';', ',', ' '], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() is { } first
        && first.IndexOf('@') > 0 && first.IndexOf('@') < first.Length - 1;

    /// <summary>
    /// Tên vai trò của nhân viên (dbo.ACL_ROLES_USERS → ACL_ROLES, bỏ dòng DELETED); <paramref name="userIds"/> null = mọi nhân viên.
    /// Administrator / ALL xem mọi khách; Administrator / CS gán người phụ trách khách mới.
    /// Máy chưa nạp 2 bảng ACL (vd laptop dev) → coi như không ai có vai trò, ghi cảnh báo, đăng nhập vẫn chạy.
    /// </summary>
    private async Task<Dictionary<int, List<string?>>> RoleNamesAsync(IReadOnlyCollection<int>? userIds, CancellationToken ct)
    {
        if (userIds is { Count: 0 }) return [];
        try
        {
            var links = db.VietAnRoleUsers.AsNoTracking().Where(ru => ru.UserId != null && ru.Deleted != true);
            if (userIds is not null) links = links.Where(ru => userIds.Contains(ru.UserId!.Value));
            var rows = await links
                .Join(db.VietAnRoles.AsNoTracking().Where(r => r.Deleted != true), ru => ru.RoleId, r => (int?)r.Id, (ru, r) => new { ru.UserId, r.Name })
                .ToListAsync(ct);
            return rows.GroupBy(x => x.UserId!.Value).ToDictionary(g => g.Key, g => g.Select(x => x.Name).ToList());
        }
        catch (Microsoft.Data.SqlClient.SqlException e) when (e.Number == 208) // Invalid object name
        {
            logger.LogWarning("Chưa có bảng dbo.ACL_ROLES / ACL_ROLES_USERS — bỏ qua vai trò nhân viên");
            return [];
        }
    }

    public async Task<IReadOnlyDictionary<long, CustomerSalesName>> GetSalesNamesAsync(IReadOnlyCollection<long> customerIds, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<long, CustomerSalesName>();
        foreach (var chunk in customerIds.Where(id => id > 0).Distinct().Chunk(1000))
        {
            var rows = await db.Customers.AsNoTracking().Where(c => chunk.Contains(c.Id))
                .Join(db.VietAnUsers.AsNoTracking(), c => c.AccountManagerId, u => u.Id, (c, u) => new { c.Id, u.FirstName, u.LastName })
                .ToListAsync(cancellationToken);
            foreach (var r in rows)
            {
                var full = $"{r.FirstName?.Trim()} {r.LastName?.Trim()}".Trim();
                if (full.Length > 0) result[r.Id] = new(full, SalesShortName(r.FirstName, r.LastName));
            }
        }
        return result;
    }

    /// <summary>
    /// Tên ngắn sale trên shipping mark: USERS.LAST_NAME như hệ thống cũ (vd "M.Hạnh", "Thúy Kiều (Sale)"). 19/11/2026, đo máy chủ:
    /// 23 nhân viên đang phụ trách khách để trống LAST_NAME (son.hieu 3783 khách) → dùng FIRST_NAME; ~20 nhân viên LAST_NAME chỉ là phần
    /// trong ngoặc ghép sau họ tên ("(sale HCM)", "(Hồng Quanh)") → in FIRST_NAME + LAST_NAME ("An Lê (sale HCM)"). Hàm thuần — có test.
    /// </summary>
    internal static string? SalesShortName(string? firstName, string? lastName)
    {
        var last = Clean(lastName);
        var first = Clean(firstName);
        if (last is null) return first;
        return last.StartsWith('(') && first is not null ? $"{first} {last}" : last;
    }

    public async Task<IReadOnlyDictionary<int, string>> GetVietAnUserNamesAsync(IReadOnlyCollection<int> userIds, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<int, string>();
        foreach (var chunk in userIds.Where(id => id > 0).Distinct().Chunk(1000))
        {
            var rows = await db.VietAnUsers.AsNoTracking().Where(u => chunk.Contains(u.Id)).Select(u => new { u.Id, u.UserName }).ToListAsync(cancellationToken);
            foreach (var r in rows) if (!string.IsNullOrWhiteSpace(r.UserName)) result[r.Id] = r.UserName.Trim();
        }
        return result;
    }

    public async Task<IReadOnlyDictionary<long, string>> GetContactLoginNamesAsync(IReadOnlyCollection<long> contactIds, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<long, string>();
        foreach (var chunk in contactIds.Where(id => id > 0).Distinct().Chunk(1000))
        {
            var rows = await db.ContactLogins.AsNoTracking().Where(c => chunk.Contains(c.Id)).ToListAsync(cancellationToken);
            foreach (var r in rows) if (!string.IsNullOrWhiteSpace(r.UserName)) result[r.Id] = r.UserName.Trim();
        }
        return result;
    }

    public async Task<IReadOnlyList<CustomerSummary>> SearchCustomersAsync(string? query, int? managerId, int take,
        CancellationToken cancellationToken = default)
    {
        // Khách mới (chưa mã) chưa có tên = nhân viên bấm "Tạo khách mới" rồi bỏ dở: không liệt kê (nút đó tự dùng lại dòng này; khách đã có đơn vẫn hiện theo đơn gần đây).
        var customers = db.Customers.AsNoTracking()
            .Where(c => (c.Code != null && c.Code.Trim() != "") || (c.CompanyName != null && c.CompanyName.Trim() != ""));
        if (managerId is { } id) customers = customers.Where(await ScopeOfAsync(id, cancellationToken));
        // Gõ 1 phần là đủ (chứa), không phân biệt hoa / thường và dấu tiếng Việt: "saigon", "cong ty viet" đều ra.
        if (Clean(query) is { } q)
        {
            const string ci = "Latin1_General_100_CI_AI";
            customers = customers.Where(c => EF.Functions.Collate(c.Code!, ci).Contains(q) || EF.Functions.Collate(c.CompanyName!, ci).Contains(q)
                || EF.Functions.Collate(c.InvoiceName!, ci).Contains(q) || EF.Functions.Collate(c.ContactName!, ci).Contains(q)
                || EF.Functions.Collate(c.Phone!, ci).Contains(q) || EF.Functions.Collate(c.Tel!, ci).Contains(q)
                || EF.Functions.Collate(c.LoginUserName!, ci).Contains(q));
        }
        var rows = await customers.OrderByDescending(c => c.Status == null).ThenBy(c => c.Code)
            .Take(Math.Clamp(take, 1, 200)).ToListAsync(cancellationToken);
        return await ToSummariesAsync(rows, cancellationToken);
    }

    /// <summary>
    /// Nhân viên đăng nhập được khi chưa xóa, STATUS = ACTIVE và có mật khẩu. Hàm thuần — có test.
    /// </summary>
    /// <param name="roleNames">Vai trò ở dbo.ACL_ROLES_USERS: Administrator / ALL → xem mọi khách; Administrator / CS → gán người phụ trách khách mới.</param>
    internal static VietAnUserLogin? ToLogin(VietAnUser? u, IReadOnlyCollection<string?>? roleNames = null, DateTime? now = null)
    {
        if (u is null || ToAccountManager(u) is not { Active: true } manager || string.IsNullOrEmpty(u.Password)) return null;
        var roles = roleNames ?? [];
        // Phạm vi theo vai trò ở dbo.ACL_ROLES_USERS: Administrator / ALL = mọi khách; Sale / CS / khác = khách có
        // TCustomer.Staff_ID là mình. Không dùng USERS.IS_ADMIN / VIEW_CUSTOMER_ALL — dữ liệu cũ bật cho cả sale nên sale thấy hết khách.
        return new VietAnUserLogin(u.Id, manager.UserName, manager.FullName, VietAnRoles.SeesAllCustomers(roles),
            u.Password, manager.Email, NewCustomerRules.CanAssign(roles), VietAnRoles.IsAdministrator(roles),
            now is { } time ? NewCustomerRules.PausedUntil(roles, time) : null,
            IsSales: roles.Any(n => n is not null && NewCustomerRules.SalesRoles.Contains(n.Trim())));
    }

    public async Task<DuplicateCustomer?> FindDuplicateCustomerAsync(long excludeId, string? phone, CancellationToken cancellationToken = default)
    {
        var keys = DuplicateCustomerRules.PhoneKeys(phone);
        if (keys.Count == 0) return null;
        // Lọc thô trên SQL: ô SĐT (bỏ khoảng trắng . - ( ) +) chứa 9 số cuối; rồi tách từng số, so đúng ở bộ nhớ.
        var ids = new HashSet<long>();
        foreach (var key in keys)
            ids.UnionWith(await db.Database.SqlQuery<long>($"""
                SELECT TOP 50 [CustomerID] AS [Value] FROM [dbo].[TCustomer]
                WHERE [CustomerID] <> {excludeId} AND (
                    REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(ISNULL([ContactPhone], N''), N' ', N''), N'.', N''), N'-', N''), N'(', N''), N')', N''), N'+', N'') LIKE N'%' + {key} + N'%'
                 OR REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(ISNULL([Tel], N''), N' ', N''), N'.', N''), N'-', N''), N'(', N''), N')', N''), N'+', N'') LIKE N'%' + {key} + N'%'
                 OR REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(ISNULL([Phone], N''), N' ', N''), N'.', N''), N'-', N''), N'(', N''), N')', N''), N'+', N'') LIKE N'%' + {key} + N'%')
                """).ToListAsync(cancellationToken));
        if (ids.Count == 0) return null;
        var candidates = await db.Customers.AsNoTracking().Where(c => ids.Contains(c.Id))
            .OrderBy(c => c.Status == null).ThenBy(c => c.Id).ToListAsync(cancellationToken);
        var hit = candidates.FirstOrDefault(c =>
            new[] { c.ContactPhone, c.Tel, c.Phone }.Any(p => DuplicateCustomerRules.SamePhone(keys, p)));
        if (hit is null) return null;
        var manager = (await GetAccountManagersAsync([hit.Id], cancellationToken)).GetValueOrDefault(hit.Id);
        return new DuplicateCustomer(ToSummary(hit), manager?.UserName);
    }

    public async Task<long> CreateNewCustomerAsync(int staffId, CancellationToken cancellationToken = default)
    {
        var id = await newCustomers.CreateAsync(staffId, cancellationToken);
        assignments.Forget(id);
        return id;
    }

    public async Task<long?> SplitNewCustomerAsync(CustomerSummary current, NewCustomerInfo sender, int staffId, CancellationToken cancellationToken = default)
    {
        if (!current.IsNew || !DuplicateCustomerRules.IsOtherSender(current, sender)) return null;
        if (await FindDuplicateCustomerAsync(current.Id, sender.Phone, cancellationToken) is not { } dup)
            return (await GetVietAnUserAsync(staffId, cancellationToken))?.NewCustomerPausedUntil is null
                ? await CreateNewCustomerAsync(staffId, cancellationToken)
                : 0;
        // Người gửi này đã có dòng khách mới của cùng người phụ trách (vd bill trước vừa tách ra) → dùng lại; khách khác → để bước chặn trùng báo lỗi.
        return dup.Customer.IsNew && current.ManagerId is { } managerId
            && (await GetByIdAsync(dup.Customer.Id, cancellationToken))?.ManagerId == managerId ? dup.Customer.Id : null;
    }

    public bool IsOtherSender(NewCustomerInfo holder, NewCustomerInfo sender) => DuplicateCustomerRules.IsOtherSender(holder, sender);

    public Task<string?> FillNewCustomerAsync(long customerId, NewCustomerInfo info, int modifiedBy, CancellationToken cancellationToken = default) =>
        newCustomers.FillAsync(customerId, info, modifiedBy, cancellationToken);

    public async Task<bool> AssignNewCustomerManagerAsync(long customerId, int managerId, int modifiedBy, CancellationToken cancellationToken = default)
    {
        // Sale / CS, hoặc chính người đang gán (quản trị / CS nhận khách về mình).
        if (managerId != modifiedBy && !(await GetSupportStaffAsync(cancellationToken)).Any(s => s.Id == managerId)) return false;
        if (!await newCustomers.AssignManagerAsync(customerId, managerId, modifiedBy, cancellationToken)) return false;
        // Ghi sổ đã gán: gán đúng người tạo khách (Staff_ID = Reg_ID) vẫn hiện tên người phụ trách, không còn "Chưa gán".
        assignments.MarkAssigned(customerId);
        return true;
    }

    public async Task<IReadOnlyList<CustomerTypeOption>> GetCustomerTypesAsync(CancellationToken cancellationToken = default) =>
        // Như form khách hàng của CMS: nhóm "LoaiKhachHang", giá trị lưu ở TCustomer.CustomerTypeID = Option1 (không phải BaseID).
        await db.Database.SqlQuery<CustomerTypeOption>($"""
            IF OBJECT_ID(N'dbo.TBaseCode', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.TGroupBaseCode', N'U') IS NOT NULL
                SELECT TRY_CAST(B.Option1 AS int) AS Id, B.Name
                FROM dbo.TBaseCode B JOIN dbo.TGroupBaseCode G ON G.GroupID = B.GroupID
                WHERE G.KeyWord = N'LoaiKhachHang' AND B.Option1 <> N'' AND TRY_CAST(B.Option1 AS int) IS NOT NULL AND B.Name IS NOT NULL
                ORDER BY B.SortOrder, B.Name;
            ELSE
                SELECT 0 AS Id, N'' AS Name WHERE 1 = 0;
            """).ToListAsync(cancellationToken);

    public async Task<bool> SetNewCustomerTypeAsync(long customerId, int typeId, int modifiedBy, CancellationToken cancellationToken = default) =>
        (await GetCustomerTypesAsync(cancellationToken)).Any(t => t.Id == typeId)
        && await newCustomers.SetTypeAsync(customerId, typeId, modifiedBy, cancellationToken);

    public async Task<IReadOnlyList<AccountManager>> GetSupportStaffAsync(CancellationToken cancellationToken = default)
    {
        var ids = (await RoleNamesAsync(null, cancellationToken)).Where(r => NewCustomerRules.IsSupportStaff(r.Value)).Select(r => r.Key).ToList();
        if (ids.Count == 0) return [];
        var users = await db.VietAnUsers.AsNoTracking().Where(u => ids.Contains(u.Id)).ToListAsync(cancellationToken);
        return users.Select(ToAccountManager).OfType<AccountManager>().Where(m => m.Active).OrderBy(m => m.FullName).ToList();
    }

    /// <summary>
    /// Nhân viên CMS → thông tin hiển thị: họ tên = FIRST_NAME + LAST_NAME (thiếu thì tên đăng nhập), SĐT di động → SĐT cơ quan (bỏ giá trị không phải số điện thoại),
    /// đang hoạt động khi STATUS = ACTIVE. Nhân viên đã xóa (DELETED) coi như chưa phân công → null. Hàm thuần — có test.
    /// </summary>
    internal static AccountManager? ToAccountManager(VietAnUser u)
    {
        if (u.Deleted == true) return null;
        var name = string.Join(' ', new[] { u.FirstName, u.LastName }.Select(Clean).OfType<string>());
        var userName = Clean(u.UserName) ?? u.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new AccountManager(u.Id, userName, name.Length > 0 ? name : userName, Clean(u.Email), Phone(u.MobilePhone) ?? Phone(u.WorkPhone),
            u.BranchId, string.Equals(Clean(u.Status), "ACTIVE", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Ô SĐT của CMS có khi ghi ngày sinh (vd "01/01/1987") — chỉ nhận chuỗi giống số điện thoại: ≥ 8 chữ số, không có "/".</summary>
    internal static string? Phone(string? value) =>
        Clean(value) is { } v && !v.Contains('/') && v.Count(char.IsAsciiDigit) >= 8 ? v : null;

    /// <summary>
    /// Tên / email / SĐT: ưu tiên thông tin người liên hệ, không có thì lấy của công ty.
    /// SĐT: cột đầu tiên có số điện thoại theo thứ tự ContactPhone → Tel → Phone (<see cref="CustomerPhone"/>).
    /// </summary>
    private CustomerSummary ToSummary(LegacyCustomer c) => ToSummary(c, NewCustomerRules.IsNew(c.Status));

    private CustomerSummary ToSummary(LegacyCustomer c, bool isNew) => new(
        c.Id,
        Clean(c.Code) ?? c.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
        (isNew && Clean(c.CompanyName) is { } name ? NewCustomerRules.PlainName(name) : Clean(c.CompanyName)) ?? Clean(c.ContactName) ?? "",
        Clean(c.ContactName),
        Clean(c.ContactEmail) ?? Clean(c.Email),
        CustomerPhone(c.ContactPhone, c.Tel, c.Phone),
        Clean(c.Address1),
        Clean(c.TaxCode),
        Clean(c.InvoiceName),
        Clean(c.LoginUserName),
        isNew,
        NewCustomerRules.ManagerPending(isNew, c.AccountManagerId, c.CreatedBy, assignments.IsAssigned(c.Id)),
        NeedsInfo: NewCustomerRules.NeedsInfo(c, VietnamTime.Now(clock)),
        CustomerTypeId: c.CustomerTypeId);

    /// <summary>
    /// SĐT khách: cột đầu tiên có ≥ 6 chữ số (như ô điện thoại của form tạo đơn). Dữ liệu cũ hay ghi tên người / ghi chú vào
    /// ContactPhone ("Nguyễn Đức Vũ", "VAT 8%") trong khi Tel / Phone có số thật — trước 20/11/2026 lấy cột không trống đầu tiên
    /// nên người gửi mất số. Không cột nào có số thì để trống.
    /// </summary>
    internal static string? CustomerPhone(params string?[] columns) =>
        columns.Select(Clean).FirstOrDefault(v => v is not null && v.Count(char.IsAsciiDigit) >= 6);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
