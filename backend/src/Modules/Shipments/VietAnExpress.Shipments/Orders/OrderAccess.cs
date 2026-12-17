using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.Catalog;
using VietAnExpress.Shipments.Contracts;
using VietAnExpress.Shipments.OrderData;

namespace VietAnExpress.Shipments.Orders;

internal static class OrderErrors
{
    public static Error NotFound(string bill) => Error.NotFound("ORDER_NOT_FOUND", $"Không tìm thấy đơn {bill}");
    public static readonly Error DraftNotFound = Error.NotFound("DRAFT_NOT_FOUND", "Không tìm thấy đơn nháp");
    public static readonly Error SalesNotAssigned = Error.BusinessRule("SALES_NOT_ASSIGNED",
        "Khách mới chưa gán nhân viên kinh doanh — bấm \"Gán nhân viên\" ở khung Thông tin người gửi, chọn sale rồi in lại");
    public static readonly Error NewCustomerPaused = Error.BusinessRule("NEW_CUSTOMER_PAUSED",
        "Người gửi này là khách mới khác — sale đang tạm dừng tạo khách mới, nhờ CS tạo giúp");
    public static readonly Error DraftChanged = Error.Conflict("DRAFT_CHANGED",
        "Đơn này vừa được in hoặc xóa ở nơi khác — vui lòng tải lại danh sách");
    public static readonly Error TermsNotAccepted =
        Error.BusinessRule("TERMS_NOT_ACCEPTED", "Vui lòng đọc và đồng ý Điều khoản dịch vụ trước khi in bill");
    public static readonly Error InvalidPayload =
        Error.BusinessRule("DRAFT_INVALID_PAYLOAD", "Dữ liệu đơn nháp không đọc được — vui lòng mở đơn và lưu lại");
    public static readonly Error CustomerNotFound = Error.BusinessRule("CUSTOMER_NOT_FOUND",
        "Không tìm thấy hồ sơ khách hàng — vui lòng liên hệ nhân viên kinh doanh Việt An");
    public static Error CustomerExists(string? code, string name, string? manager) => DuplicateCustomerErrors.Exists(code, name, manager);
    public static readonly Error CustomerRequired =Error.Forbidden("ORDER_CUSTOMER_REQUIRED",
        "Vui lòng đăng nhập bằng tài khoản khách hàng để tạo đơn");
}

/// <summary>
/// Phạm vi đơn trong dbo.MaVanDon: <paramref name="CustomerId"/> của khách; <paramref name="StaffId"/> có giá trị thì
/// chỉ lấy đơn tài khoản con đó tạo (MaVanDon.Customer_Staff_ID).
/// Nhân viên Việt An xem đơn khách mình phụ trách: <paramref name="CustomerIds"/> = các khách đó, <paramref name="AllCustomers"/> = mọi khách.
/// </summary>
/// <param name="Administrator">Nhân viên Việt An vai trò Administrator — xem đơn không giới hạn thời gian (<see cref="OrderAccess.WithinHistory"/>).</param>
/// <param name="CmsOrderIds">MaVanDon.ID của bill dbo.MaVanDon ghi mã khách chung của sale mà dbo.Orders (CMS) đã gán cho khách này
/// (<see cref="ICmsAssignedBills"/>, 02/12/2026) — chỉ có ở phạm vi đọc đơn của 1 khách.</param>
internal sealed record OrderScope(long CustomerId, long? StaffId, IReadOnlyList<long>? CustomerIds = null, bool AllCustomers = false,
    bool Administrator = false, IReadOnlyList<long>? CmsOrderIds = null)
{
    /// <summary>Đơn của nhiều khách (trang "Đơn các khách hàng") — dòng cần kèm mã / tên khách.</summary>
    public bool IsManaged => AllCustomers || CustomerIds is not null;
}

/// <summary>
/// Phạm vi đơn: khách chỉ thấy / ghi đơn có CustomerID = mã khách của mình (dbo.TCustomer.CustomerID).
/// Tài khoản con chỉ thấy đơn và nháp mình tạo; tài khoản chính thấy hết.
/// </summary>
internal sealed class OrderAccess(ICurrentUser user, ICustomersApi customers, TimeProvider? clock = null, ICmsAssignedBills? cmsBills = null)
{
    /// <summary>Chưa đăng nhập bằng tài khoản khách → không thấy đơn nào (Id không tồn tại).</summary>
    private const long NoCustomer = -1;

    public bool IsCustomer => user.CustomerId is not null;

    /// <summary>Tài khoản con đang đăng nhập (ghi vào MaVanDon.Customer_Staff_ID khi tạo đơn); null = tài khoản chính.</summary>
    public long? CreatorStaffId => user.StaffId;

    public async Task<OrderScope> ScopeAsync(CancellationToken ct)
    {
        var scope = new OrderScope(user.CustomerId ?? NoCustomer, user.RestrictedStaffId());
        // Nhân viên Việt An làm thay khách: quản trị xem đơn không giới hạn thời gian.
        return user.VietAnUserId is { } agentId && await customers.GetVietAnUserAsync(agentId, ct) is { IsAdministrator: true }
            ? scope with { Administrator = true }
            : scope;
    }

    /// <param name="managed">true = đơn mọi khách nhân viên Việt An đang đăng nhập phụ trách (không phụ thuộc khách đang chọn).</param>
    /// <remarks>
    /// Phạm vi 1 khách (tài khoản chính / nhân viên làm thay, không phải tài khoản con) thêm bill CMS đã gán khách này (<see cref="OrderScope.CmsOrderIds"/>) —
    /// overload này dùng cho các chỗ đọc đơn: danh sách, chi tiết / hành trình, in, xuất bảng kê, copy, thư viện mặt hàng.
    /// </remarks>
    public async Task<OrderScope> ScopeAsync(bool managed, CancellationToken ct)
    {
        if (managed) return await ManagedScopeAsync(ct);
        var scope = await ScopeAsync(ct);
        if (cmsBills is null || scope.StaffId is not null || scope.CustomerId <= 0) return scope;
        var ids = await cmsBills.OrderIdsAsync(scope.CustomerId, ct);
        return ids.Count == 0 ? scope : scope with { CmsOrderIds = ids };
    }

    /// <summary>
    /// Phạm vi như CMS / trang chọn khách: vai trò Administrator = mọi khách, còn lại khách có TCustomer.Staff_ID = USERS.ID.
    /// Không phải nhân viên Việt An / nhân viên đã khóa → không thấy đơn nào.
    /// </summary>
    private async Task<OrderScope> ManagedScopeAsync(CancellationToken ct)
    {
        if (user.VietAnUserId is not { } agentId || await customers.GetVietAnUserAsync(agentId, ct) is not { } agent)
            return new OrderScope(NoCustomer, null);
        return agent.ViewAllCustomers
            ? new OrderScope(NoCustomer, null, AllCustomers: true, Administrator: agent.IsAdministrator)
            : new OrderScope(NoCustomer, null, await customers.GetCustomerIdsOfManagerAsync(agent.Id, ct), Administrator: agent.IsAdministrator);
    }

    /// <summary>
    /// Gắn mã / tên khách vào dòng đơn khi xem đơn của nhiều khách (<see cref="OrderScope.IsManaged"/>); phạm vi 1 khách thì giữ nguyên.
    /// Khách không còn hồ sơ → tên ghi trên đơn (MaVanDon.CustomerName).
    /// </summary>
    public async Task<IReadOnlyList<OrderDto>> WithCustomersAsync(
        OrderScope scope, IReadOnlyList<(LegacyOrder Order, OrderDto Dto)> rows, CancellationToken ct)
    {
        if (!scope.IsManaged || rows.Count == 0) return [.. rows.Select(r => r.Dto)];
        var ids = rows.Select(r => r.Order.CustomerId).OfType<long>().Distinct().ToList();
        var found = (await customers.GetByIdsAsync(ids, ct)).ToDictionary(c => c.Id);
        var agents = await customers.GetVietAnUserNamesAsync([.. rows.Select(r => r.Order.CreateUser ?? 0).Where(id => id > 0).Distinct()], ct)
            ?? new Dictionary<int, string>();
        var subs = await customers.GetContactLoginNamesAsync([.. rows.Select(r => r.Order.CustomerStaffId ?? 0).Where(id => id > 0).Distinct()], ct)
            ?? new Dictionary<long, string>();
        return [.. rows.Select(r => r.Dto with
        {
            Customer = CustomerOf(r.Order, found) is { } c
                ? c with { CreatedBy = CreatorOf(r.Order, agents, subs, found), SenderName = r.Order.SenderName?.Trim() is { Length: > 0 } s ? s : null }
                : null
        })];
    }

    /// <summary>
    /// Tên đăng nhập người tạo đơn (cột "Người tạo" của trang Đơn các khách hàng). Ưu tiên: nhân viên Việt An tạo giúp (CreateUser &gt; 0) →
    /// tài khoản con (Customer_Staff_ID &gt; 0) → tài khoản chính của khách. Không tra được → null. Hàm thuần — có test.
    /// </summary>
    internal static string? CreatorOf(LegacyOrder o, IReadOnlyDictionary<int, string> agents, IReadOnlyDictionary<long, string> subs,
        IReadOnlyDictionary<long, CustomerSummary> customersById)
    {
        if (o.CreateUser is > 0) return agents.GetValueOrDefault(o.CreateUser.Value);
        if (o.CustomerStaffId is > 0) return subs.GetValueOrDefault(o.CustomerStaffId.Value);
        return o.CustomerId is { } id && customersById.GetValueOrDefault(id)?.LoginUserName is { Length: > 0 } login ? login.Trim() : null;
    }

    /// <summary>Bảng kê nhiều khách: CustomerID → "mã — tên công ty". Phạm vi 1 khách → null (bảng kê không có cột khách).</summary>
    public async Task<IReadOnlyDictionary<long, string>?> CustomerLabelsAsync(OrderScope scope, IEnumerable<LegacyOrder> orders, CancellationToken ct)
    {
        if (!scope.IsManaged) return null;
        var ids = orders.Select(o => o.CustomerId).OfType<long>().Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<long, string>();
        return (await customers.GetByIdsAsync(ids, ct)).ToDictionary(c => c.Id, c => $"{c.Code} — {c.CompanyName}");
    }

    private static OrderCustomerDto? CustomerOf(LegacyOrder o, IReadOnlyDictionary<long, CustomerSummary> found)
    {
        if (o.CustomerId is not { } id) return null;
        var c = found.GetValueOrDefault(id);
        return new OrderCustomerDto(id.ToString(System.Globalization.CultureInfo.InvariantCulture), c?.Code ?? "", c?.CompanyName ?? o.CustomerName?.Trim() ?? "");
    }

    /// <summary>Số khách tối đa khớp 1 từ khóa "kh".</summary>
    private const int CustomerMatchLimit = 200;

    /// <summary>
    /// Thẻ tìm "kh" / "Tất cả" (trang Đơn các khách hàng): từ khóa → CustomerID khớp mã / tên / tên hóa đơn / người liên hệ / SĐT / tên đăng nhập
    /// (dbo.TCustomer qua module Customers). Phạm vi 1 khách ("Đơn hàng của tôi") → rỗng (không truy vấn).
    /// </summary>
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<long>>> CustomerMatchesAsync(OrderScope scope, GetOrdersQuery q, CancellationToken ct)
    {
        var result = new Dictionary<string, IReadOnlyList<long>>();
        if (!scope.IsManaged) return result;
        var tags = OrderListFilter.SearchTags(q.Q, q.SearchField);
        // Dán nhiều mã bill ở "Tất cả" chỉ tra đúng mã, không cần dò bảng khách cho từng mã.
        var exactBills = OrderListFilter.UsesExactBills("all", [.. tags.Where(t => t.Field == "all").Select(t => t.Value)]);
        foreach (var term in tags.Where(t => t.Field == OrderListFilter.CustomerField || (t.Field == "all" && !exactBills)).Select(t => t.Value).Distinct())
            result[term] = [.. (await customers.SearchCustomersAsync(term, null, CustomerMatchLimit, ct)).Select(c => c.Id)];
        return result;
    }

    /// <summary>Khách chỉ xem được đơn tạo trong ngần này tháng gần nhất (01/12/2026).</summary>
    public const int CustomerHistoryMonths = 6;

    /// <summary>Ngày đầu tiên khách còn xem được đơn (theo ngày giờ Việt Nam). Hàm thuần — có test.</summary>
    public static DateTime CustomerHistoryStart(DateTime today) => today.Date.AddMonths(-CustomerHistoryMonths);

    /// <summary>Nhân viên Việt An chỉ xem đơn tạo trong ngần này năm gần nhất (01/12/2026).</summary>
    public const int StaffHistoryYears = 3;

    /// <summary>Ngày đầu tiên nhân viên Việt An còn xem được đơn. Hàm thuần — có test.</summary>
    public static DateTime StaffHistoryStart(DateTime today) => today.Date.AddYears(-StaffHistoryYears);

    /// <summary>
    /// Giới hạn đơn xem được (danh sách, chi tiết, hành trình, in, xuất bảng kê): khách / tài khoản con chỉ thấy đơn tạo trong
    /// <see cref="CustomerHistoryMonths"/> tháng gần nhất; nhân viên Việt An (làm thay khách hoặc trang "Tất cả đơn hàng") <see cref="StaffHistoryYears"/> năm;
    /// vai trò Administrator không giới hạn.
    /// </summary>
    public IQueryable<LegacyOrder> WithinHistory(IQueryable<LegacyOrder> query, OrderScope scope)
    {
        if (scope.Administrator) return query;
        var today = VietnamTime.Now(clock ?? TimeProvider.System);
        var start = scope.IsManaged || user.VietAnUserId is not null ? StaffHistoryStart(today) : CustomerHistoryStart(today);
        return query.Where(o => o.CreateDate >= start);
    }

    public IQueryable<LegacyOrder> Apply(IQueryable<LegacyOrder> query, OrderScope scope)
    {
        if (scope.AllCustomers) return query.Where(o => o.CustomerId != null && o.CustomerId > 0);
        if (scope.CustomerIds is { } ids) return query.Where(o => o.CustomerId != null && ids.Contains(o.CustomerId.Value));
        if (scope.CmsOrderIds is { Count: > 0 } cms)
            query = query.Where(o => o.CustomerId == scope.CustomerId || cms.Contains(o.Id));
        else
            query = query.Where(o => o.CustomerId == scope.CustomerId);
        // Customer_Staff_ID là tài khoản con chỉ khi khách tự tạo (CreateUser 0): CRM / phần mềm cũ cho nhân viên tạo bill ghi vào cột này
        // mã nhân viên phụ trách (USERS.ID — 08/12/2026), trùng số với ID tài khoản con thì tài khoản con thấy nhầm bill đó.
        return scope.StaffId is { } staffId
            ? query.Where(o => o.CustomerStaffId == staffId && (o.CreateUser == null || o.CreateUser == 0))
            : query;
    }

    /// <summary>
    /// Ghi người tạo vào MaVanDon.Customer_Staff_ID (cột hệ thống cũ = người liên hệ / nhân viên của khách,
    /// dbo.TCustomer_NguoiLienLac.ID): tài khoản con → ID của mình, tài khoản chính → 0 như hệ thống cũ.
    /// </summary>
    /// <remarks>
    /// Nhân viên Việt An làm thay khách: thêm MaVanDon.CreateUser / ModifyUser = USERS.ID (khách tự làm = 0 như hệ thống cũ) —
    /// khách thấy nhãn "Việt An tạo giúp".
    /// </remarks>
    public void StampCreator(LegacyOrder order)
    {
        order.CustomerStaffId = CreatorStaffId ?? 0;
        order.CreateUser = order.ModifyUser = VietAnUserId;
    }

    /// <summary>Người sửa / in gần nhất: MaVanDon.ModifyUser = USERS.ID khi nhân viên Việt An làm thay, 0 = khách.</summary>
    public void StampModifier(LegacyOrder order) => order.ModifyUser = VietAnUserId;

    private int VietAnUserId => user.VietAnUserId ?? 0;

    /// <summary>Khách ghi đơn vào dbo.MaVanDon — kèm tên công ty, người liên hệ để điền người gửi.</summary>
    public async Task<Result<LegacyCustomerRef>> WriterAsync(CancellationToken ct)
    {
        if (user.CustomerId is not { } customerId) return Result.Failure<LegacyCustomerRef>(OrderErrors.CustomerRequired);
        var customer = await customers.GetByIdAsync(customerId, ct);
        if (customer is null) return Result.Failure<LegacyCustomerRef>(OrderErrors.CustomerNotFound);
        return new LegacyCustomerRef(customer.Id, customer.CompanyName, customer.ContactName, customer.Phone, customer.Email, customer.IsNew,
            customer.Address, customer.TaxCode);
    }

    /// <summary>
    /// Như <see cref="WriterAsync"/> nhưng chỉ để xem trước (không ghi): nhân viên Việt An đang làm khách mới chưa lưu
    /// (chưa có dòng TCustomer — 08/12/2026) thì dùng khách mới trống, ID 0.
    /// </summary>
    public Task<Result<LegacyCustomerRef>> PreviewWriterAsync(CancellationToken ct) =>
        user.CustomerId is null && user.VietAnUserId is not null
            ? Task.FromResult(Result.Success(new LegacyCustomerRef(0, "", null, null, null, IsNew: true)))
            : WriterAsync(ct);

    /// <summary>
    /// Khách mới mà số điện thoại người gửi trùng khách đã có (kể cả dòng khách mới sale khác tạo hôm trước) → không cho tạo khách mới
    /// (20/11/2026, người dùng chốt: không xét tên — khách cá nhân hay để tên thường). Khách đã có / SĐT không trùng → null.
    /// </summary>
    public async Task<Error?> ExistingCustomerAsync(long customerId, bool isNew, string? phone, CancellationToken ct)
    {
        if (!isNew || await customers.FindDuplicateCustomerAsync(customerId, phone, ct) is not { } dup) return null;
        return OrderErrors.CustomerExists(dup.Customer.Code, dup.Customer.CompanyName, dup.ManagerName);
    }

    /// <summary>
    /// Khách mới (nút "Tạo khách mới" của nhân viên Việt An): người gửi của bill vừa in → hồ sơ dbo.TCustomer, để CS hoàn thiện ở CMS.
    /// Khách không phải khách mới / đã được CS hoàn thiện (hết đánh dấu khách mới) thì module Customers bỏ qua.
    /// </summary>
    public async Task<string?> FillNewCustomerAsync(long customerId, OrderPayload payload, CancellationToken ct)
    {
        var s = payload.Shipper;
        return await customers.FillNewCustomerAsync(customerId,
            new NewCustomerInfo(s.Company, s.Contact, s.Tel, s.Address, s.TaxId, s.Email), VietAnUserId, ct);
    }

    /// <summary>
    /// Nhân viên đang làm 1 khách mới nhưng in bill cho người gửi khác → dòng khách mới riêng cho người đó (03/12/2026 — trước các bill
    /// dùng chung 1 dòng TCustomer, tên người in sau đè người in trước nên PM tìm không ra khách). Cùng người → null.
    /// </summary>
    public async Task<long?> SplitNewCustomerAsync(CustomerSummary current, string? name, string? phone, string? address, CancellationToken ct) =>
        VietAnUserId > 0 ? await customers.SplitNewCustomerAsync(current, new NewCustomerInfo(name, null, phone, address, null, null), VietAnUserId, ct) : null;

    /// <summary>
    /// Nháp nhân viên lưu lúc khách còn là khách mới (tên khách trên đơn = tên người gửi), nay CS đã hoàn thiện hồ sơ khách đó thành tên khác
    /// → vẫn phải xét như khách mới, không thì bill của người khác bị gắn vào khách vừa hoàn thiện. CS chỉ thêm đuôi vào tên
    /// ("Nguyễn Văn A 036****309") thì vẫn là khách đó. Hàm thuần — có test.
    /// </summary>
    public static bool DraftedAsNewCustomer(CustomerSummary owner, string? orderCustomerName, string? senderName, int? createdBy)
    {
        var name = orderCustomerName?.Trim() ?? "";
        return !owner.IsNew && createdBy > 0 && name.Length > 0 && string.Equals(name, senderName?.Trim(), StringComparison.OrdinalIgnoreCase)
            && !owner.CompanyName.StartsWith(name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Dòng khách mới tách ra giữ nguyên nhân viên phụ trách của khách mới đang làm.</summary>
    public async Task KeepManagerAsync(long customerId, CustomerSummary current, CancellationToken ct)
    {
        if (current.ManagerId is { } managerId) await customers.AssignNewCustomerManagerAsync(customerId, managerId, VietAnUserId, ct);
    }
}

