# Nhật ký thay đổi

## 18/12/2026 — Open API: hủy bill chưa đi ngay, không qua CS (chưa build)
- `POST /open/v1/shipments/{billCode}/cancel`: bill chưa gửi / chưa POD / kho chưa nhận → `MaVanDon.Status 2` mọi bill của đơn, lý do vào nhật ký "Đơn đã xóa" (người xóa "Open API"), trả `CANCELLED` (`OpenApi/CancelOpenApiShipment.cs`). Trước tạo yêu cầu hủy `TContact` chờ CS.
- Bill đã đi vẫn `409 ALREADY_SHIPPED`. Yêu cầu hủy cũ đang chờ CS giữ luồng cũ. Sandbox hủy ngay như vậy. Đã sửa `web/docs/OPEN_API.md`; `OPEN_API.html` chưa cập nhật.

## 17/12/2026 — Trang dev Open API cho khách (dev.vietanexpress.com.vn, chưa build)
- App riêng `web/dev-portal/` (đăng nhập kiểu ShipElevator, Tổng quan, Khóa API, IP, Đơn hàng + ngăn chi tiết, Nhật ký, Tài khoản); backend `Shipments/DeveloperPortal/`, `/api/v1/developer/*` — API_CONTRACT §9.1.
- Mật khẩu trang dev ở 2 cột mới `vietan_openapi.ApiClient` (`update-2026-12-17-openapi-dev-portal.sql`); quản trị cấp mật khẩu tạm ở CRM, khách bắt đổi lần đầu. Xem secret phải nhập lại mật khẩu, ghi nhật ký. Khóa Sandbox khách tự cấp lại, khóa thật chỉ quản trị.
- Chưa làm: quên mật khẩu qua email, tiếng Anh; đơn thật hiện trạng thái API chứ không phải từng chặng của hãng.

## 16/12/2026 — Ô MST / CCCD người gửi kiểm tra định dạng (chưa build, chỉ test local)
- Theo Thông tư 142/2026/TT-BTC: nhận MST 10 số, MST chi nhánh 10 số-3 số, CCCD 12 số, "NN-" + số hộ chiếu; gõ thì tự in hoa, bỏ ký tự lạ (`order-form/lib/shipper-tax-id.ts`). Sai dạng báo đỏ, không lưu / in được.
- Giá trị đúng như hồ sơ khách cũ (`TCustomer.TaxCode`) tạm để nguyên (schema `shipper.profileTaxId`, không lưu). Bắt buộc với hàng hóa: công tắc `SHIPPER_TAX_ID_REQUIRED` (tạm false, chờ quản lý / CS). Dưới ô có link Chính sách bảo mật. Backend cùng quy tắc (`OrderData/ShipperTaxIdRule.cs`): lưu nháp, in bill → 400 `SHIPPER_TAX_INVALID`; import Excel chuẩn hóa (in hoa, bỏ khoảng trắng) rồi báo lỗi dòng `Shipper_Tax`. MST hồ sơ (`profileTaxId`) không gửi backend.
- Dự thảo chính sách bảo mật CS-DLCN-2026.12 (12 điều — định danh người gửi theo TT 142/2026, OTP, lưu tạm đơn; tham khảo J&T 01/08/2026 + DHL Express: định nghĩa, trẻ em, nghĩa vụ khách, sàng lọc cấm vận, dịch vụ bản đồ nước ngoài, hồ sơ chuyển dữ liệu ra nước ngoài): `features/terms/content/bao-ve-du-lieu-ca-nhan-du-thao.txt` — chờ duyệt; chỉ hiện khi chạy dev (`PRIVACY_DRAFT_PREVIEW` = `import.meta.env.DEV`, `TermsDialog.tsx`), bản build vẫn 2026.09.
- Văn bản điều khoản / chính sách: dòng "- …" thành danh sách mục nhỏ, "- a) …" có nhãn a) b) (`parseTerms` `item` / `label`, block `list`). Áp dụng cả ĐKDV đang dùng — 36 dòng phụ lục dịch vụ mở rộng trước hiện như đoạn có dấu "-", nay là danh sách chấm tròn.

## 16/12/2026 — Bill in ra khung đen ở máy một số khách (chưa build)
- Máy in công ty in đúng, máy vài khách in khung nội dung đen kín, mất chữ (logo, QR vẫn trắng) → nghi trình duyệt khách bật chế độ tối ép (Chrome Auto Dark / Dark Reader / Windows tương phản cao). Chưa tái hiện được.
- Mọi trang in (`OrderDocumentRenderer.LightOnly`): `color-scheme: only light`, `darkreader-lock`, `forced-color-adjust: none`, nền trắng. Đẩy lên rồi nhờ khách in lại để xác nhận.

## 15/12/2026 — Nhân viên không nhận được email OTP; mẫu email OTP mới
- Sáng 15/12 pro43.emailserver.vn nhận thư của support@ nhưng không chuyển đi (không Spam, không báo lỗi; DNS SPF/DKIM/DMARC đúng) → 3 nhân viên không nhận OTP. Trưa tạm đẩy web.config gửi bằng Gmail cá nhân; 13:48 thử lại support@ (cả tiêu đề có mã) đều tới → lỗi phía nhà cung cấp, đã trả web.config về support@.
- `OtpEmail`: tiêu đề không có mã, mã chữ to đậm trong khung nền xanh nhạt, bỏ logo nhúng và dòng xem trước ẩn; bản chữ thuần đặt mã riêng 1 dòng (test đọc mã `bạn:\s+(\d{6})`).

## 12/12/2026 — Nhân viên vào CMS cũ được mà portal báo sai mật khẩu (ketoan.3)
- `USERS.USER_PASSWORD` = `UTF8.GetString(MD5)` do .NET Framework ghi; .NET 10 đổi byte lỗi ra số ký tự "�" khác (đo 20.000 mật khẩu: 592 lệch, ~3%) → portal so không khớp.
- `VietAnOtp.PasswordMatches` gộp mỗi dãy "�" liền nhau thành 1 ở cả 2 bên rồi mới so (20.000/20.000 khớp); test chuỗi thật .NET Framework của "pw12".

## 11/12/2026 — Tên nước ở form theo dbo.Countries; logo Bộ Công Thương
- World-countries 5.1.0 đặt TR = "Türkiye" → ô Nước đến (datalist) gõ "turk" / "turkey" không ra. `GET /geo/countries` giờ đổi tên theo `dbo.Countries` cùng mã (`LegacyCountryLookup.WithLegacyNames`: Turkey, "Korea, South", Cote D'Ivoire…) — trùng tên lưu vào đơn; đọc bảng lỗi thì giữ tên quốc tế. Import Excel vẫn khớp theo danh sách quốc tế.
- Chân trang giới thiệu: logo "Đã thông báo Bộ Công Thương" (`public/images/da-thong-bao-bct.png`) dưới dòng giới thiệu, link `COMPANY.moitNoticeUrl` (online.gov.vn).

## 09/12/2026 — CS tải POD lên hành trình (chưa build)
- Bảng "Tất cả đơn hàng": CS / quản trị có icon tải POD ở cột thao tác mỗi dòng (`PodDialog`, form dùng chung `PodForm`).
- Trang portal `/pod` "Cập nhật POD" (menu Quản lý đơn hàng, quyền `vietan.pod` chỉ CS / Administrator — trước đặt nút ở trang tra cứu ngoài, đã chuyển vào): thả PDF, portal đọc sẵn giờ giao / người ký / nơi giao (PdfPig, mẫu Detrack 3PEX), CS xem lại rồi lưu. Khách chỉ thấy sự kiện "Delivered – received by …", không thấy file.
- Lưu POD ghi cột POD của danh sách đơn CMS `dbo.Orders.BOD` = "08/12/2026 16:26, Delivered - Signed for by : RAHIM" (mẫu CS hay gõ; ghi đè); xóa POD chỉ xóa BOD khi vẫn đúng giá trị portal ghi.
- Lưu / xóa POD còn thêm / gỡ dòng POD trong `dbo.Order_TrackingDetail.Detail` (ô HTML hành trình cột Ghi chú CMS, trang tracking cũ đọc qua `p_Orders_List_Tracking`) theo mẫu bảng CS đang gõ, giữ phần CS đã gõ (`PodTrackingDetail`).
- Lưu `App_Data/pod/pods.json` + `{bill}.pdf` (backend cần quyền ghi), không ghi `Order_Tracking` nên tác vụ cũ không ghi đè; `PodOrderTracking` bọc ngoài cùng `IOrderTracking`. Bill phải có trong `dbo.Orders`. Gói mới: PdfPig 0.1.16.
- Code POD tách thành patch `backup/pod-feature/pod.patch` (29 file): build thì `git apply -R` patch → build → `git apply` lại; sửa POD xong chạy lại `python -I backup/pod-feature/split_pod.py D:/Viet-An-Express` để sinh patch mới (bản sao file có POD ở `with-pod.zip`).

## 09/12/2026 — 1 khách mới = 1 người gửi (chưa build)
- Ca thật 08–09/12: khách mới 291016 lưu nháp 2 người gửi (XYPEX + 4 đơn SHUNKAI); in XYPEX trước → khách thành XYPEX, Jane tách sang 291028, 3 nháp SHUNKAI bị bỏ lại ở XYPEX → nhân viên tưởng mất, tạo lại (918704–706); 3 nháp cũ người dùng đã xóa.
- Lưu nháp / import nháp khách mới có SĐT người gửi khác người đang giữ khách (hồ sơ → nháp sớm nhất) → `NEW_CUSTOMER_OTHER_SENDER`, form báo dưới ô Điện thoại (`Drafts/NewCustomerSender.cs`). Lưu nháp khách mới giữ người gửi cho đơn tiếp (trước xóa trống).
- In vẫn tách khách (nháp cũ lẫn người gửi) thì nháp chưa in cùng người gửi chuyển theo khách mới (`PrintDraft`).

## 08/12/2026 — Khóa tự lưu form tạo đơn theo CustomerID (đã build `2026-12-08/toi-lan3`)
- Mã khách CMS trùng giữa người khác nhau (8 cặp, vd LEHAIDANG 289829 / 290315 — phần mềm cũ không chặn trùng mã). Khóa tự lưu theo mã → nhân viên đổi giữa 2 khách trùng mã mở nhầm đơn đang điền của người kia.
- `autosaveKey` dùng `id{CustomerID}`, không có ID mới dùng mã. Lúc đẩy bản này, bản tự lưu đang dở theo khóa cũ không mở lại (1 lần).
- Còn lại chưa sửa: thông báo "chọn khách" theo mã và trang MyTracking công khai `GetByCodeAsync` lấy 1 khách bất kỳ khi mã trùng.

## 08/12/2026 — Tài khoản trùng tên đăng nhập: luôn vào dòng ID nhỏ nhất (đã build `2026-12-08/toi-lan3`)
- `TCustomer_NguoiLienLac` có tài khoản con trùng tên + mật khẩu do hệ thống cũ bấm lưu nhiều lần (laptop: 13–14, 15–17, 2022). Đăng nhập lấy dòng khớp đầu tiên không sắp xếp → lần sau có thể vào ID khác, đơn tài khoản con (lọc theo `Customer_Staff_ID`) "biến mất".
- `Auth/Login.cs` sắp xếp theo ID (tài khoản con) / CustomerID (tài khoản chính); test `Tai_khoan_con_trung_ten_va_mat_khau_luon_vao_dong_ID_nho_nhat`. Dòng trùng CS khóa / xóa ở phần mềm cũ (portal không sửa data).

## 08/12/2026 — Customer_Staff_ID: tài khoản con chỉ khi khách tự tạo (đã build `2026-12-08/toi-lan3`)
- CRM (và phần mềm cũ khi nhân viên tạo bill) ghi `MaVanDon.Customer_Staff_ID` = mã nhân viên phụ trách (`TCustomer.Staff_ID` = `USERS.ID`); portal hiểu cột này là ID tài khoản con → tài khoản con cùng khách có ID trùng mã nhân viên thấy nhầm bill. Laptop: 6/6 dòng `CreateUser` 0 đúng tài khoản con, 4/4 dòng `CreateUser` > 0 là mã nhân viên.
- Nay lọc tài khoản con thêm `CreateUser` 0 / NULL (`OrderAccess.Apply`); test `Tai_khoan_con_khong_thay_bill_nhan_vien_tao_trung_so_Customer_Staff_ID`. Test 2 người cùng in nhận cả `DRAFT_NOT_FOUND` (người sau tới khi đơn đã in xong).

## 08/12/2026 — Nháp portal được phần mềm cũ in: coi là đơn đã in (đã build `2026-12-08/toi-lan3`)
- Phần mềm cũ in nháp portal (`Status 0`) chỉ ghi `OrderNumber`, giữ `Status 0` (laptop: MaVanDon 914395, bill 6193378 đã vào `dbo.Orders`). Portal vẫn để ở "Đơn nháp & chưa in" → In lại cấp số mới đè bill đã đi, Xóa nháp mất dòng; "Đơn hàng của tôi" không hiện bill.
- Nay có số bill = đã in bất kể Status (`LegacyOrder.IsUnprinted` = `OrderNumber` NULL, query filter, `DraftStore.LockAsync`, `OrderSource.ActiveOrDeleted`); test `Nhap_portal_da_duoc_phan_mem_cu_in_la_don_da_in`.
- Phần mềm cũ / CRM lưu vận đơn chưa in = `Status 1` + `OrderNumber` NULL (không phải lỗi; portal không hiện ở danh sách đơn).

## 08/12/2026 — Tạo khách mới không thêm dòng TCustomer trống (đã build `2026-12-08/toi-lan3`)
- Trước: bấm "Tạo khách mới" là thêm ngay dòng trống (bỏ ngang thì nằm lại, bấm lại dùng lại dòng cũ → CustomerID lệch thứ tự ngày tạo).
- Nay phiên khách mới chưa lưu (`pendingNewCustomer`, claim refresh `pnc`, không `CustomerId`); dòng thêm lúc lưu nháp / import nháp / in / gán NV kinh doanh đầu tiên (`useEnsureCustomer`), SĐT người gửi trùng khách đã có thì báo `CUSTOMER_EXISTS` trước khi thêm. Xem trước import dùng khách trống (`OrderAccess.PreviewWriterAsync`).
- Dọn dòng trống cũ trên máy chủ: `backend/scripts/update-2026-12-08-xoa-dong-khach-moi-trong.sql` (xem trước rồi mới COMMIT; laptop có 6 dòng).

## 08/12/2026 — Ô "Khách mới" liên 2 giữ tới khi CS Update ở CMS (đã build `2026-12-08/toi-lan3`)
- Trước: khách mới (`TCustomer.Status` trống) điền đủ SĐT / địa chỉ / email / loại khách ngay lúc tạo bill thì liên 2 mất ô (bill 6194111). Nay `NewCustomerRules.NeedsInfo` = `Status` trống **hoặc** (tạo ≤ 30 ngày và còn thiếu ô) — chỉ hết khi CS bổ sung đủ và bấm Update ở CMS.
- Ô bắt buộc thêm **Công nợ** (`TCustomer.CongNo`, "0" = Thu trước) và **Nhân viên kế toán** (`TCustomer.Int01` — cột CMS dùng, 0 / NULL = chưa chọn); portal chỉ đọc. CMS nhãn "New" chưa xét 2 ô này.
- Nhãn "Khách mới" ở thanh trên (đang làm thay khách) và trang Chọn khách cũng theo luật này (`SessionUser.needsInfo`, `ActableCustomer.needsInfo` — chỉ hiển thị; cờ `newCustomer` / `isNew` điều khiển nghiệp vụ vẫn chỉ xét `Status` trống).
- Công nợ / NV kế toán chỉ xét khách tạo từ 09/12/2026 (`NewCustomerRules.DebtFieldsFrom`, CRM mới chạy từ ngày này); khách trước đó giữ 4 ô cũ.

## 08/12/2026 — Nhãn "Sẵn sàng in" ở Đơn nháp khớp với nút In (đã build `2026-12-08/toi`, lần 2)
- Trước nhãn dùng kiểm tra riêng lỏng hơn (`DraftOrders.IsReady` chỉ xét tên, nước, địa chỉ 1, hub) nên đơn Mỹ thiếu thành phố / bang vẫn ghi "Sẵn sàng in", bấm In mới báo thiếu. Nay `ToDto` / `IsReady` dùng đúng `PrintReadiness.Missing` của In.

## 08/12/2026 — Tracking Solid Logistics (Úc) (đã build `2026-12-08/toi`)
- Bill đại lý SOLID (`Orders.SupplierID` 133, `Solid:SupplierIds`) chưa giao: lúc mở xem hành trình portal gọi `trackingcenter.solidlogistics.com.au/api/get-tracking-events/con/{ConnectAWB}` (miễn phí, không key), ghép như SPX (database thắng), đệm 30 phút, `Solid:Enabled` = false để tắt. Code `Tracking/Solid*.cs`.
- API chỉ nhận `ConnectAWB` (8976500…, 36CB… — mã AusPost đầy đủ hoặc 12 ký tự đầu), không nhận số bill Việt An; lô cũ (vd 8976500042902) Solid báo "Not Found". Đã giao = sự kiện bắt đầu "Delivered" (đoán, chưa thấy mẫu thật).

## 07/12/2026 — Ô "Bỏ qua invoice" mở cho khách Shop / cá nhân (đã build `2026-12-07/toi`)
- Trước chỉ nhân viên Việt An thấy; nay khách và tài khoản con cũng thấy, trừ khách loại FWD (tên loại ở danh mục `LoaiKhachHang` của CMS có "FWD"). Khách chưa có loại vẫn thấy.
- Backend: `SessionUserDto.Forwarder` (`Auth/ForwarderRule.cs`, `SessionService.ForwarderAsync`); web: `create-order/lib/skip-invoice.ts`.

## 07/12/2026 — Hồ sơ khách mới: Tên invoice + ô Điện thoại CMS (đã build `2026-12-07/trua-12h`)
- In bill khách mới ghi thêm `InvoiceCustomerName` = `CustomerName` và SĐT vào `Tel` (ô "Điện thoại" CMS); vẫn ghi `Phone` (ô "Di động") vì PM tìm khách theo `Phone`. Code: `NewCustomers/NewCustomerStore.FillAsync`.
- Dùng lại dòng khách trống của nhân viên (`CreateAsync`) thì đặt lại `RegDate` = lúc dùng — trước giữ ngày bấm "Tạo khách mới" lần đầu nên CMS hiện "Ngày tạo" cũ (SOFAVI book 07/12 hiện 03/12).
- Khách chưa import ở CMS = `TCustomer.Status IS NULL` (66 khách có tên trên máy chủ 07/12).

## 05/12/2026 — Chuyên tuyến UK khai invoice bằng GBP (đã build `2026-12-07/trua-12h`)
- Thêm UK → GBP vào quy tắc tiền tệ theo hub (`hubCurrency` web + `HubCurrencyRule` backend); Singapore vẫn SGD như cũ.

## 05/12/2026 — Mỗi kiện 1 bill: Chuyên tuyến AU_AuPost / EU / Canada / UK (đã build `2026-12-05/trua-12h`)
- In & cấp bill đơn N kiện tách thành N vận đơn (`Drafts/PackageBills.cs`), mỗi bill 1 kiện + invoice của kiện đó; trước 1 bill nhiều invoice. Phí vận chuyển khai trên invoice chỉ ở bill đầu.
- AU_Toll bỏ khai từng kiện (invoice chung); thêm UK. Danh sách hub ở cả web `PER_PACKAGE_INVOICE_HUBS` và backend `PackageBills`.
- Import Excel: sửa hub chọn trên trang bị báo không có trong danh mục, hub ghi trong file làm `Dich_Vu` thiếu tên hãng ("USA" thay "Chuyên tuyến|USA").
- Import Excel: các tuyến này đơn > 1 kiện báo lỗi, phải tách mỗi kiện 1 đơn.

## 04/12/2026 — Tạm dừng sale tạo khách mới tới thứ Hai 07/12 (đã build `toi-lan-3`)
- Tự mở lại 11h ngày 07/12 (`NewCustomerRules.SalePausedUntil`); quản trị / CS không bị. Chặn cả nút, copy đơn sang khách mới và in bill tự tách khách mới.

## 04/12/2026 — Gán loại khách lúc tạo bill khách mới (đã build `toi-lan-2`)
- CS / quản trị chọn ở hộp "Gán nhân viên", sale có nút "Gán loại khách"; lưu `TCustomer.CustomerTypeID` như CMS. Mỗi khách gán 1 lần, sửa trong CMS. Không bắt buộc khi in bill.
- Khách mới = `Status` trống (trước: `Status` và `CustomerTypeID` cùng trống) — gán loại không làm mất trạng thái khách mới.
- Bỏ khung nhắc "NV kinh doanh" trong hộp gán nhân viên.

## 04/12/2026 — Ô "Khách mới" trên bill A4 liên 2 (đã build `toi-lan-2`)
- Chuyển xuống dòng email, có khung, đổi chữ "KM- Cần Bổ sung Thông tin" → "Khách mới".
- Ô theo đúng nhãn "Khách mới · Cần bổ sung" của CMS (`NewCustomerRules.NeedsInfo`): khách tạo ≤ 30 ngày còn thiếu SĐT / địa chỉ / email / loại KH, hoặc CS chưa lưu lần nào; mất khi điền đủ, hoặc CMS gán bill sang khách đã đủ hồ sơ (`dbo.Orders.CustomerID`, `ICmsAssignedBills.CustomerIdsAsync`).
- `/noi_bo` đang có phiên khách: "Đăng nhập tài khoản khác" ở lại đúng form đang mở (đã build).

## 03/12/2026 — Rà chức năng tạo khách mới theo thủ tục CMS (chưa build)
- PM gán bill theo đúng `CustomerName`: khách mới trùng tên khách cũ thì bill vào khách cũ → trùng tên thì hồ sơ ghi kèm SĐT che như CS đặt (`Nguyễn Văn A 036****309`); tên trên bill A4 không đổi.
- `MaVanDon.CustomerName` luôn ghi lại theo tên hồ sơ lúc in (lệch tên thì PM không gán được khách).
- Nháp lưu lúc khách còn mới, CS hoàn thiện hồ sơ xong mới in: người gửi khác vẫn tách khách riêng (`OrderAccess.DraftedAsNewCustomer`).
- Dòng khách mới trống dùng lại thì bỏ đánh dấu "đã gán NV" của lần trước.

## 03/12/2026 — Mã khách tự đặt cho khách mới
- In bill đầu tiên: `CustomerCode` = tên người gửi in hoa, không dấu, không cách, không ký tự đặc biệt (khách lẻ, shop, công ty như nhau): Nguyễn Thuý An → `NGUYENTHUYAN`.
- Trùng mã thì thêm SĐT che giữa như mã cũ: `NGUYENTHUYAN036****309`. Ô mã đã có (CS sửa) thì giữ nguyên.
- "Khách mới" = `Status` và `CustomerTypeID` cùng trống; CS lưu hồ sơ ở CMS là hết khách mới. Code: `Customers/NewCustomers/NewCustomerRules.cs`.

## 03/12/2026 — Quét bill khách mới ở PM hiện khách "-" (CHỜ KIỂM TRA)
- Bill 6199859: PM hiện khách "-", tìm không ra. Đã xác nhận: 3 người gửi dùng chung hồ sơ 290941, tên người in sau đè người in trước; SĐT nằm ở ô `Tel` trong khi PM tìm theo `Phone`; mã khách trống.
- Đã sửa: mỗi người gửi 1 hồ sơ, SĐT ghi `Phone`, có mã khách. Khách cũ lưu sai để nguyên (người dùng chốt).
- Còn lại: đẩy bản `publish/2026-12-03/toi`, in 1 bill khách mới rồi quét ở PM. Vẫn "-" thì chụp màn hình PM (không có mã nguồn PM để đọc).
- Lưu ý: màn hình nhập đơn của PM khớp khách theo đúng `CustomerName`, trùng tên thì lấy người đầu tiên.
