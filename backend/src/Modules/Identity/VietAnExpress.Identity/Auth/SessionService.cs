using VietAnExpress.Customers.Contracts;
using VietAnExpress.Identity.Contracts;
using VietAnExpress.Identity.Staff;
using VietAnExpress.SharedKernel.Authorization;
using VietAnExpress.Identity.VietAnStaff;

namespace VietAnExpress.Identity.Auth;

/// <summary>
/// Tạo phiên đăng nhập (access + refresh token) cho tài khoản chính của khách (dbo.TCustomer — admin) hoặc tài khoản con (nhân viên).
/// Quyền khai báo trong code (các module, vai trò "customer") — admin nhận tất cả; tài khoản con nhận mọi quyền
/// trừ <see cref="IdentityPermissions.AdminOnly"/> (không phân quyền riêng từng người).
/// </summary>
internal sealed class SessionService(
    ITokenService tokens, ICustomersApi customers, IEnumerable<IPermissionProvider> permissionProviders, VietAnSessionRegistry? vietAnSessions = null)
{
    /// <summary>
    /// "Dấu mật khẩu" refresh token của nhân viên Việt An: mật khẩu + mã phiên hiện hành (<see cref="VietAnSessionRegistry"/>) — đổi mật khẩu
    /// hoặc đăng nhập ở máy khác đều làm token cũ hết làm mới được.
    /// </summary>
    public string VietAnStamp(VietAnUserLogin agent) =>
        tokens.VietAnPasswordStamp(agent.Id, vietAnSessions?.Current(agent.Id) is { Length: > 0 } sid ? $"{agent.Password}|{sid}" : agent.Password);

    private static readonly string[] AdminRoles = [SystemRoles.Customer];
    private static readonly string[] StaffRoles = [SystemRoles.CustomerStaff];
    private static readonly string[] VietAnRoles = [SystemRoles.VietAnStaff];
    /// <summary>Quyền riêng của nhân viên Việt An, có cả khi chưa chọn khách.</summary>
    private static readonly string[] VietAnOwnPermissions =
        [IdentityPermissions.ActForCustomer, IdentityPermissions.ManageSupportRequests, Shipments.Contracts.ShipmentsPermissions.ManagedOrders];

    private readonly IReadOnlyList<PermissionDefinition> _customerPermissions = permissionProviders
        .SelectMany(p => p.GetPermissions())
        .Where(p => p.DefaultRoles.Contains(SystemRoles.Customer))
        .DistinctBy(p => p.Code)
        .OrderBy(p => p.Code, StringComparer.Ordinal)
        .ToList();

    // Tính 1 lần cho mỗi instance (danh sách quyền cố định trong code).
    private IReadOnlyList<string>? _permissions;
    private IReadOnlyList<string>? _staffPermissions;

    /// <summary>Quyền của tài khoản chính (admin).</summary>
    public IReadOnlyList<string> Permissions => _permissions ??= _customerPermissions.Select(p => p.Code).ToList();

    /// <summary>Quyền của tài khoản chính: mọi quyền của khách, trừ MyTracking khi CMS chưa cho phép (TCustomer.ViewLinkTracking ≠ 1).</summary>
    public IReadOnlyList<string> MainPermissions(CustomerLogin login) =>
        login.MyTrackingAllowed ? Permissions : Permissions.Where(p => p != IdentityPermissions.MyTracking).ToList();

    /// <summary>Quyền của tài khoản con: mọi quyền của khách trừ quyền chỉ tài khoản chính có.</summary>
    public IReadOnlyList<string> StaffPermissions =>
        _staffPermissions ??= Permissions.Where(p => !IdentityPermissions.AdminOnly.Contains(p)).ToList();

    /// <summary>Null nếu tài khoản không còn đăng nhập được (hồ sơ khách không còn / chưa có mật khẩu).</summary>
    /// <param name="authTime">Gia hạn phiên: lần nhập mật khẩu gốc (giữ giới hạn Jwt:MaxSessionDays); null = vừa nhập mật khẩu.</param>
    public async Task<AuthSession?> StartAsync(CustomerLogin login, bool persistent, CancellationToken ct, DateTimeOffset? authTime = null)
    {
        if (!login.HasPassword) return null;
        var user = await BuildUserAsync(login, ct);
        if (user is null) return null;

        var access = tokens.CreateAccessToken(login.CustomerId, null, user.UserName, AdminRoles, user.Permissions);
        var refresh = tokens.CreateRefreshToken(login.CustomerId, null, tokens.PasswordStamp(login.CustomerId, login.Password!), persistent, authTime);
        return new AuthSession(user, access.Token, access.ExpiresAt, refresh.Token, refresh.ExpiresAt, persistent);
    }

    /// <summary>Null nếu tài khoản con đã bị khóa hoặc hồ sơ khách cha không còn.</summary>
    public async Task<AuthSession?> StartAsync(StaffAccount staff, bool persistent, CancellationToken ct, DateTimeOffset? authTime = null)
    {
        var user = await BuildUserAsync(staff, ct);
        if (user is null) return null;

        var access = tokens.CreateAccessToken(staff.CustomerId, staff.Id, user.UserName, StaffRoles, user.Permissions);
        var refresh = tokens.CreateRefreshToken(staff.CustomerId, staff.Id,
            tokens.PasswordStamp(staff.CustomerId, staff.Password, staff.Id), persistent, authTime);
        return new AuthSession(user, access.Token, access.ExpiresAt, refresh.Token, refresh.ExpiresAt, persistent);
    }

    /// <summary>
    /// Quyền nhân viên Việt An làm thay khách: như tài khoản chính trừ nhóm Tài khoản của khách (MyTracking, tài khoản con, đổi mật khẩu —
    /// người dùng chốt 02/11/2026), thêm chọn khách + quản lý hỗ trợ. Chưa chọn khách → chỉ quyền riêng.
    /// </summary>
    public IReadOnlyList<string> VietAnPermissions(CustomerSummary? customer) =>
        customer is null
            ? VietAnOwnPermissions
            : [.. Permissions.Where(p => !IdentityPermissions.AdminOnly.Contains(p)), .. VietAnOwnPermissions];

    /// <summary>
    /// Phiên nhân viên Việt An (dbo.USERS). <paramref name="customer"/> null = chưa chọn khách; phạm vi khách do nơi gọi kiểm tra
    /// (<c>VietAnScope</c>). Refresh token mang dấu mật khẩu nhân viên — đổi mật khẩu ở CMS / khóa nhân viên thì phiên hết hiệu lực.
    /// </summary>
    public AuthSession Start(VietAnUserLogin agent, CustomerSummary? customer, bool persistent, DateTimeOffset? authTime = null,
        bool pendingNewCustomer = false)
    {
        var pending = pendingNewCustomer && customer is null;
        var user = pending ? BuildPendingNewCustomer(agent) : BuildUser(agent, customer);
        var customerId = customer?.Id ?? 0;
        var access = tokens.CreateAccessToken(customerId, null, agent.UserName, VietAnRoles, user.Permissions, vietAnUserId: agent.Id);
        var refresh = tokens.CreateRefreshToken(customerId, null, VietAnStamp(agent), persistent, authTime, agent.Id, pending);
        return new AuthSession(user, access.Token, access.ExpiresAt, refresh.Token, refresh.ExpiresAt, persistent);
    }

    /// <summary>
    /// "Khách mới chưa lưu" (08/12/2026): bấm "Tạo khách mới" chưa tạo dòng TCustomer — CustomerID chỉ cấp lúc lưu nháp / in / gán
    /// đầu tiên (web gọi lại /auth/vietan/customers/new) nên đúng thứ tự tạo khách, không còn dòng trống. Phiên không có claim khách
    /// (API dữ liệu khách từ chối hoặc trả rỗng — không ghi nhầm khách 0), chỉ quyền form tạo đơn.
    /// </summary>
    private SessionUserDto BuildPendingNewCustomer(VietAnUserLogin agent) =>
        new(0, agent.UserName, agent.FullName, AccountTypes.VietAn, "", "", null, null,
            AvatarUrl: null, DefaultBranch: null, VietAnRoles, WithPod(agent, PendingNewCustomerPermissions),
            IsAdmin: true, AgentUserName: agent.UserName, AgentName: agent.FullName, NewCustomer: true,
            CanAssignManager: agent.CanAssignManager,
            // Như khách mới vừa tạo: sale tạo thì tự là NV kinh doanh; người khác phải gán trước khi in.
            ManagerPending: !agent.IsSales, SalesPending: !agent.IsSales,
            ManagerId: agent.IsSales ? agent.Id : null, ManagerName: agent.IsSales ? agent.FullName : null,
            IsAdministrator: agent.IsAdministrator, NewCustomerPausedUntil: agent.NewCustomerPausedUntil,
            PendingNewCustomer: true);

    /// <summary>
    /// CS / quản trị (vai trò CS / Administrator): thêm quyền tải POD lên hành trình (09/12/2026).
    /// Quản lý Open API chỉ vai trò Administrator (17/12/2026, chủ dự án: CS chưa).
    /// </summary>
    private static IReadOnlyList<string> WithPod(VietAnUserLogin agent, IReadOnlyList<string> permissions) =>
        !agent.CanAssignManager ? permissions
        : agent.IsAdministrator ? [.. permissions, Shipments.Contracts.ShipmentsPermissions.Pod, Shipments.Contracts.ShipmentsPermissions.OpenApi]
        : [.. permissions, Shipments.Contracts.ShipmentsPermissions.Pod];

    private static readonly string[] PendingNewCustomerPermissions =
    [
        .. VietAnOwnPermissions,
        // View: tra mã HS, nhóm hàng, thư viện mặt hàng của form — danh sách đơn với phiên không có khách thì rỗng (OrderAccess NoCustomer).
        Shipments.Contracts.ShipmentsPermissions.View,
        Shipments.Contracts.ShipmentsPermissions.Create, Shipments.Contracts.ShipmentsPermissions.Update,
        Shipments.Contracts.ShipmentsPermissions.IssueBill
    ];

    /// <summary>Hồ sơ khách đang làm thay (điền sẵn người gửi như tài khoản chính) + tên nhân viên Việt An.</summary>
    public SessionUserDto BuildUser(VietAnUserLogin agent, CustomerSummary? customer) =>
        customer is null
            ? new SessionUserDto(0, agent.UserName, agent.FullName, AccountTypes.VietAn, "", "", null, null,
                AvatarUrl: null, DefaultBranch: null, VietAnRoles, WithPod(agent, VietAnPermissions(null)),
                IsAdmin: false, AgentUserName: agent.UserName, AgentName: agent.FullName, CanAssignManager: agent.CanAssignManager,
                IsAdministrator: agent.IsAdministrator, NewCustomerPausedUntil: agent.NewCustomerPausedUntil)
            : new SessionUserDto(customer.Id, agent.UserName, agent.FullName, AccountTypes.VietAn,
                customer.Code, customer.CompanyName, customer.ContactName, customer.Email,
                AvatarUrl: null, DefaultBranch: null, VietAnRoles, WithPod(agent, VietAnPermissions(customer)),
                Phone: customer.Phone, Address: customer.Address, TaxCode: customer.TaxCode, IsAdmin: true,
                AgentUserName: agent.UserName, AgentName: agent.FullName, NewCustomer: customer.IsNew, CanAssignManager: agent.CanAssignManager,
                ManagerPending: customer.ManagerPending, SalesPending: customer.SalesPending,
                ManagerId: customer.ManagerId, ManagerName: customer.ManagerName, IsAdministrator: agent.IsAdministrator,
                CustomerTypeId: customer.CustomerTypeId, NewCustomerPausedUntil: agent.NewCustomerPausedUntil, NeedsInfo: customer.NeedsInfo);

    public async Task<SessionUserDto?> BuildUserAsync(CustomerLogin login, CancellationToken ct)
    {
        var customer = await customers.GetByIdAsync(login.CustomerId, ct);
        if (customer is null) return null;

        var userName = string.IsNullOrWhiteSpace(login.UserName) ? customer.Code : login.UserName.Trim();
        return new SessionUserDto(
            login.CustomerId, userName, customer.ContactName ?? customer.CompanyName, AccountTypes.Customer,
            customer.Code, customer.CompanyName, customer.ContactName, customer.Email,
            AvatarUrl: null, DefaultBranch: null, AdminRoles, MainPermissions(login),
            Phone: customer.Phone, Address: customer.Address, TaxCode: customer.TaxCode, IsAdmin: true,
            Forwarder: await ForwarderAsync(customer.CustomerTypeId, ct));
    }

    /// <summary>
    /// Tài khoản con: tên công ty, địa chỉ lấy hàng, MST lấy của khách cha (đơn thuộc công ty);
    /// người liên hệ, điện thoại, email là của nhân viên — form tạo đơn điền sẵn người gửi theo đúng người đang tạo đơn.
    /// Nhân viên chưa có điện thoại / email thì để trống (không lấy của công ty), người tạo đơn tự nhập.
    /// </summary>
    public async Task<SessionUserDto?> BuildUserAsync(StaffAccount staff, CancellationToken ct)
    {
        if (!staff.IsActive) return null;
        var customer = await customers.GetByIdAsync(staff.CustomerId, ct);
        if (customer is null) return null;

        return new SessionUserDto(
            staff.CustomerId, staff.UserName, staff.FullName, AccountTypes.Staff,
            customer.Code, customer.CompanyName, staff.FullName, staff.Email,
            AvatarUrl: null, DefaultBranch: null, StaffRoles, StaffPermissions,
            Phone: staff.Phone, Address: customer.Address, TaxCode: customer.TaxCode, IsAdmin: false,
            Forwarder: await ForwarderAsync(customer.CustomerTypeId, ct));
    }

    /// <summary>Khách loại FWD (tên loại ở danh mục "LoaiKhachHang" của CMS) — ẩn ô "Bỏ qua invoice" với khách (07/12/2026).</summary>
    private async Task<bool> ForwarderAsync(int? customerTypeId, CancellationToken ct)
    {
        if (customerTypeId is null) return false;
        var types = await customers.GetCustomerTypesAsync(ct);
        return ForwarderRule.IsForwarder(types.FirstOrDefault(t => t.Id == customerTypeId)?.Name);
    }
}
