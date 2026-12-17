using VietAnExpress.Customers.Contracts;
using VietAnExpress.Customers.NewCustomers;
using VietAnExpress.Customers.Profiles;
using VietAnExpress.Customers.Shared;
using VietAnExpress.Customers.VietAnUsers;
using Xunit;

namespace VietAnExpress.Identity.Tests;

/// <summary>Nhân viên Việt An phụ trách khách (TCustomer.Staff_ID → USERS) — chuẩn bị cho CMS.</summary>
public class AccountManagerTests
{
    [Fact]
    public void Ho_ten_ghep_ten_va_ho_sdt_uu_tien_di_dong()
    {
        var m = CustomersApi.ToAccountManager(new VietAnUser
        {
            Id = 9, UserName = " vo.hanh ", FirstName = "Hạnh Võ", LastName = "M.Hạnh", Email = "hanh@vietan.vn",
            MobilePhone = " ", WorkPhone = "028 3948 3949", Status = "ACTIVE", BranchId = 2
        });

        Assert.Equal(new AccountManager(9, "vo.hanh", "Hạnh Võ M.Hạnh", "hanh@vietan.vn", "028 3948 3949", 2, true), m);
    }

    [Fact]
    public void SDT_khach_lay_cot_dau_tien_co_so_dien_thoai()
    {
        // Dữ liệu laptop 20/11/2026: ContactPhone ghi tên người, số thật ở Phone.
        Assert.Equal("0395.103.816", CustomersApi.CustomerPhone("Nguyễn Đức Vũ", null, "0395.103.816"));
        Assert.Equal("0901954970", CustomersApi.CustomerPhone("ketoan@lasuzie.com", " 0901954970 ", "0869197393"));
        Assert.Equal("0330 685 470", CustomersApi.CustomerPhone("0330 685 470", "0330 685 470", null));
        Assert.Null(CustomersApi.CustomerPhone("VAT 8%", " ", null));
    }

    [Fact]
    public void Ten_ngan_sale_tren_shipping_mark_uu_tien_LAST_NAME_trong_thi_FIRST_NAME()
    {
        Assert.Equal("Thúy Kiều (Sale)", CustomersApi.SalesShortName("Thúy Kiều Lê", " Thúy Kiều (Sale) "));
        // 19/11/2026: 23 nhân viên trên máy chủ để trống LAST_NAME (son.hieu: FIRST_NAME "S.Hiếu") → nhãn vẫn có tên.
        Assert.Equal("S.Hiếu", CustomersApi.SalesShortName("S.Hiếu", null));
        Assert.Equal("Huyền Mai (Sale HCM)", CustomersApi.SalesShortName(" Huyền Mai (Sale HCM) ", "  "));
        Assert.Null(CustomersApi.SalesShortName(" ", null));
        // LAST_NAME chỉ là phần trong ngoặc ghép sau họ tên → in cả FIRST_NAME (không còn nhãn chỉ có "[(sale HCM)]").
        Assert.Equal("An Lê (sale HCM)", CustomersApi.SalesShortName("An Lê", "(sale HCM)"));
        Assert.Equal("Quanh Nguyễn (Hồng Quanh)", CustomersApi.SalesShortName("Quanh Nguyễn", " (Hồng Quanh) "));
        Assert.Equal("(Sale HN)", CustomersApi.SalesShortName(null, "(Sale HN)"));
        Assert.Equal("M.Hạnh", CustomersApi.SalesShortName("Hạnh Võ (Boss)", "M.Hạnh"));
    }

    [Fact]
    public void Thieu_ten_thi_dung_ten_dang_nhap_nhan_vien_da_xoa_coi_nhu_chua_phan_cong()
    {
        var noName = CustomersApi.ToAccountManager(new VietAnUser { Id = 7, UserName = "son.hieu", Status = "INACTIVE" })!;
        Assert.Equal(("son.hieu", false), (noName.FullName, noName.Active));

        Assert.Null(CustomersApi.ToAccountManager(new VietAnUser { Id = 3, UserName = "cu", Deleted = true }));
    }

    [Fact]
    public void Nhan_vien_dang_nhap_portal_khi_ACTIVE_chua_xoa_co_mat_khau_IS_ADMIN_VIEW_CUSTOMER_ALL_khong_mo_rong_pham_vi()
    {
        var u = new VietAnUser { Id = 7, UserName = "vo.hanh", Status = "ACTIVE", Password = "246810" };
        Assert.Equal(new VietAnUserLogin(7, "vo.hanh", "vo.hanh", false, "246810"), CustomersApi.ToLogin(u));
        // Dữ liệu cũ bật IS_ADMIN / VIEW_CUSTOMER_ALL cho cả sale → không dùng; phạm vi chỉ theo vai trò (06/11/2026).
        Assert.False(CustomersApi.ToLogin(new VietAnUser { Id = 7, UserName = "a", Status = "ACTIVE", Password = "1", IsAdmin = true }, ["Sale", "ALL"])!.ViewAllCustomers);
        Assert.False(CustomersApi.ToLogin(new VietAnUser { Id = 7, UserName = "a", Status = "ACTIVE", Password = "1", ViewCustomerAll = 1 }, ["Sale"])!.ViewAllCustomers);
        Assert.Null(CustomersApi.ToLogin(new VietAnUser { Id = 7, UserName = "a", Status = "INACTIVE", Password = "1" }));
        Assert.Null(CustomersApi.ToLogin(new VietAnUser { Id = 7, UserName = "a", Status = "ACTIVE", Password = "1", Deleted = true }));
        Assert.Null(CustomersApi.ToLogin(new VietAnUser { Id = 7, UserName = "a", Status = "ACTIVE", Password = "" }));
    }

    [Theory]
    [InlineData(1157, null, 1157, false, true)]             // sale phụ trách (Staff_ID)
    [InlineData(20, "1157|", 1157, true, true)]             // CS được gán ở SubTer (như CMS)
    [InlineData(20, "1157|", 1157, false, false)]           // sale không tính SubTer
    [InlineData(20, "1158|1157|1159|", 1157, true, true)]
    [InlineData(20, "1158| 1157 |1159", 1157, true, true)]  // khoảng trắng, thiếu "|" cuối
    [InlineData(20, "11570|1158|", 1157, true, false)]      // không khớp 1 phần mã
    [InlineData(20, "", 1157, true, false)]
    [InlineData(20, null, 1157, true, false)]
    public void Pham_vi_khach_Staff_ID_chi_CS_tinh_them_SubTer(int staffId, string? subTer, int agent, bool cs, bool expected) =>
        Assert.Equal(expected, VietAnExpress.Customers.Profiles.CustomerScope.Matches(staffId, subTer, agent, cs));

    [Fact]
    public void Chi_sale_bi_gioi_han_khach_vai_tro_khac_xem_het()
    {
        Assert.True(VietAnRoles.SeesAllCustomers(["CS"]));
        Assert.True(VietAnRoles.SeesAllCustomers(["cs", "Sale"]));
        Assert.True(VietAnRoles.SeesAllCustomers(["Accounting"]));
        Assert.False(VietAnRoles.SeesAllCustomers(["Sale"]));
        Assert.False(VietAnRoles.SeesAllCustomers([" sales "]));
        Assert.False(VietAnRoles.SeesAllCustomers(["Sale", "ALL"]));
        Assert.False(VietAnRoles.SeesAllCustomers([null, " "]));
        Assert.True(VietAnRoles.UsesSubTer(["cs"]));
        Assert.False(VietAnRoles.UsesSubTer(["Sale", "ALL"]));
    }

    [Fact]
    public void Vai_tro_Administrator_o_ACL_ROLES_xem_moi_khach()
    {
        Assert.True(VietAnRoles.SeesAllCustomers(["Sale", " administrator "]));
        Assert.True(VietAnRoles.SeesAllCustomers(["Sale", "CS", "ALL", null]));
        Assert.False(VietAnRoles.SeesAllCustomers([]));

        var sale = new VietAnUser { Id = 7, UserName = "a", Status = "ACTIVE", Password = "1" };
        Assert.False(CustomersApi.ToLogin(sale)!.ViewAllCustomers);
        Assert.True(CustomersApi.ToLogin(sale, ["Administrator"])!.ViewAllCustomers);
    }

    [Fact]
    public void Admin_va_CS_gan_nguoi_phu_trach_khach_moi()
    {
        var u = new VietAnUser { Id = 7, UserName = "a", Status = "ACTIVE", Password = "1" };
        Assert.False(CustomersApi.ToLogin(u, ["Sale"])!.CanAssignManager);
        Assert.True(CustomersApi.ToLogin(u, [" cs "])!.CanAssignManager);
        Assert.True(CustomersApi.ToLogin(u, ["Administrator"])!.CanAssignManager);
        Assert.False(CustomersApi.ToLogin(new VietAnUser { Id = 7, UserName = "a", Status = "ACTIVE", Password = "1", IsAdmin = true }, ["Sale"])!.CanAssignManager);

        Assert.True(NewCustomerRules.IsSupportStaff(["Accounting", "Sale"]));
        Assert.True(NewCustomerRules.IsSupportStaff(["CS"]));
        Assert.False(NewCustomerRules.IsSupportStaff(["Accounting", null]));
        Assert.True(NewCustomerRules.IsNew(null));
        Assert.False(NewCustomerRules.IsNew(4)); // CS đã lưu hồ sơ ở CMS

        // Cùng luật nhãn "Khách mới · Cần bổ sung" của CMS.
        var now = new DateTime(2026, 12, 4);
        LegacyCustomer Saved(string? email, int daysAgo, string? tel = "0866709826", string? congNo = "0", int? accountant = 1157)
        {
            var c = new LegacyCustomer();
            void Set(string name, object? value) => typeof(LegacyCustomer).GetProperty(name)!.SetValue(c, value);
            Set("Status", 1); Set("CustomerTypeId", 0); Set("Tel", tel); Set("Address1", "12 Nguyen Van Linh"); Set("Email", email);
            Set("CongNo", congNo); Set("AccountingStaffId", accountant);
            Set("RegDate", now.AddDays(-daysAgo));
            return c;
        }
        Assert.False(NewCustomerRules.NeedsInfo(Saved("a@b.vn", 4, congNo: null, accountant: 0), now)); // khách trước 09/12/2026: chưa xét công nợ / NV kế toán
        var later = new DateTime(2026, 12, 12);
        LegacyCustomer New(string? congNo = "0", int? accountant = 1157)
        {
            var c = Saved("a@b.vn", 0, congNo: congNo, accountant: accountant);
            typeof(LegacyCustomer).GetProperty("RegDate")!.SetValue(c, new DateTime(2026, 12, 9, 8, 0, 0));
            return c;
        }
        Assert.True(NewCustomerRules.NeedsInfo(New(congNo: null), later)); // chưa chọn công nợ
        Assert.True(NewCustomerRules.NeedsInfo(New(accountant: 0), later)); // chưa chọn NV kế toán
        Assert.False(NewCustomerRules.NeedsInfo(New(congNo: "0"), later)); // "0" = Thu trước là đã chọn
        // Sale tạo khách mới từ 17/12/2026: CongNo mặc định "0", in bill ghi SĐT / địa chỉ / loại khách — còn lại Status + NV kế toán.
        var fresh = New(congNo: "0", accountant: null);
        typeof(LegacyCustomer).GetProperty("Status")!.SetValue(fresh, null);
        Assert.True(NewCustomerRules.NeedsInfo(fresh, later)); // CS chưa Update ở CMS → vẫn "Khách mới"
        Assert.True(NewCustomerRules.NeedsInfo(New(congNo: "0", accountant: null), later)); // CS Update nhưng chưa chọn NV kế toán
        Assert.False(NewCustomerRules.NeedsInfo(New(congNo: "0", accountant: 1157), later)); // CS Update + có NV kế toán → hết
        Assert.False(NewCustomerRules.NeedsInfo(New(congNo: "0", accountant: null), new DateTime(2026, 12, 24))); // quá 14 ngày, thiếu kế toán không tính
        Assert.False(NewCustomerRules.NeedsInfo(Saved(null, 4), now)); // thiếu email không tính (10/12/2026)
        Assert.True(NewCustomerRules.NeedsInfo(Saved("a@b.vn", 4, tel: " "), now)); // không có Phone lẫn Tel
        var phoneOnly = Saved("a@b.vn", 4, tel: null);
        typeof(LegacyCustomer).GetProperty("Phone")!.SetValue(phoneOnly, "0362457507");
        Assert.False(NewCustomerRules.NeedsInfo(phoneOnly, now)); // có Phone là đủ
        Assert.False(NewCustomerRules.NeedsInfo(Saved("a@b.vn", 4), now)); // đủ thông tin
        Assert.True(NewCustomerRules.NeedsInfo(Saved("a@b.vn", 14, tel: " "), now)); // trong 14 ngày
        Assert.False(NewCustomerRules.NeedsInfo(Saved("a@b.vn", 15, tel: " "), now)); // quá 14 ngày
        Assert.True(NewCustomerRules.NeedsInfo(new LegacyCustomer(), now)); // CS chưa lưu lần nào
        var full = Saved("a@b.vn", 4);
        typeof(LegacyCustomer).GetProperty("Status")!.SetValue(full, null);
        Assert.True(NewCustomerRules.NeedsInfo(full, now)); // đủ ô nhưng CS chưa Update ở CMS → vẫn khách mới (08/12/2026)

        var clean = NewCustomerRules.Clean(new NewCustomerInfo("  ABC  ", "", null, new string('x', 300), " 0312 ", "a@b.vn"));
        Assert.Equal("ABC", clean.CompanyName);
        Assert.Null(clean.ContactName);
        Assert.Equal(250, clean.Address!.Length);
        Assert.Equal("0312", clean.TaxCode);
    }

    [Theory]
    [InlineData("Nguyễn Thuý An", "NGUYENTHUYAN")]
    [InlineData("Đặng Hải Đăng", "DANGHAIDANG")]
    [InlineData("MIF Work-shop", "MIFWORKSHOP")]
    [InlineData("Công ty TNHH Trà Kim Điền", "CONGTYTNHHTRAKIMDIEN")]
    [InlineData("CNV ENGINEERING CO., LTD", "CNVENGINEERINGCOLTD")]
    [InlineData("王小明", "")]
    public void Ma_khach_moi_theo_ten_nguoi_gui(string name, string code) => Assert.Equal(code, NewCustomerRules.CodeOf(name));

    [Fact]
    public void Ma_khach_moi_trung_thi_them_so_dien_thoai_che_giua_roi_toi_CustomerID()
    {
        Assert.Equal(["NGUYENVANA", "NGUYENVANA036****309", "NGUYENVANA77"], NewCustomerRules.CodeCandidates("Nguyễn Văn A", "+84 36 786 9309", 77));
        Assert.Equal(["KH77"], NewCustomerRules.CodeCandidates("王小明", "0367869309", 77));
    }

    [Fact]
    public void Ten_khach_moi_trung_thi_them_so_dien_thoai_che_giua_nhu_CS_dat()
    {
        Assert.Equal(["Nguyễn Văn A", "Nguyễn Văn A 036****309", "Nguyễn Văn A 77"], NewCustomerRules.NameCandidates("Nguyễn Văn A", "0367869309", 77));
        Assert.All(NewCustomerRules.NameCandidates(new string('a', 250), "0367869309", 290941), n => Assert.True(n.Length <= 250));
        Assert.Equal("Nguyễn Văn A", NewCustomerRules.PlainName("Nguyễn Văn A 036****309"));
        Assert.Equal("Shop 123", NewCustomerRules.PlainName("Shop 123"));
    }

    [Theory]
    [InlineData("0909 123 456", "0909 123 456")]
    [InlineData("+84 28 3948 3949", "+84 28 3948 3949")]
    [InlineData("01/01/1987", null)]
    [InlineData("123", null)]
    [InlineData(" ", null)]
    public void Chi_nhan_gia_tri_giong_so_dien_thoai(string value, string? expected) => Assert.Equal(expected, CustomersApi.Phone(value));

    [Theory]
    [InlineData("Sale", 10, true)]
    [InlineData("Sale", 11, false)]
    [InlineData("CS", 10, false)]
    [InlineData("Accounting", 10, false)]
    public void Tam_dung_tao_khach_moi_chi_sale_toi_11h_thu_hai(string role, int hour, bool paused) =>
        Assert.Equal(paused, NewCustomerRules.PausedUntil([role, "ALL"], new DateTime(2026, 12, 7, hour, 0, 0)) is not null);
}
