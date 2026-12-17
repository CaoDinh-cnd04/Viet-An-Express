# Hợp đồng API — Việt An Express Portal (frontend `web/`)

Tài liệu này liệt kê **mọi endpoint mà frontend React đang gọi**, kèm dữ liệu gửi / nhận.
Backend mới (SQL Server) chỉ cần làm đúng các hợp đồng này là frontend chạy được, không phải sửa giao diện.

- Base URL: `/api/v1` (cấu hình bằng biến `VITE_API_BASE_URL`).
- Kiểu dữ liệu TypeScript tương ứng nằm trong `web/src/features/<feature>/types.ts` hoặc `api.ts` — đó là nguồn chuẩn.
- Trạng thái: **Có sẵn** = đã có ở backend Express cũ (đã gỡ khỏi repo) và frontend đã chạy thử với nó · **Mới** = backend cần làm thêm · **Chưa làm** = backend .NET hiện tại chưa có (gọi trả 404 — frontend hiện "Chức năng đang được kết nối máy chủ"). Kiểm tra ngày 06/10/2026.

## Quy ước chung

| Mục | Quy ước |
|---|---|
| Định dạng | JSON (`Content-Type: application/json`). Riêng `POST /troubles` là `multipart/form-data`. |
| Danh sách | `{ "success": true, "count": number, "data": T[] }` |
| Một bản ghi | `{ "success": true, "data": T }` |
| Thao tác ghi | `{ "success": true, "message": "Câu thông báo tiếng Việt" , "data"?: T }` — frontend hiện `message` lên toast. |
| Lỗi | HTTP 4xx/5xx + `{ "error": "MA_LOI", "message": "Câu báo lỗi tiếng Việt" }` — frontend hiện `message`. |
| Chưa làm | Trả **404 hoặc 501** — frontend hiện "chức năng đang được kết nối máy chủ" thay vì báo lỗi. |
| Xác thực | Cookie phiên (`credentials: include`). Khi có đăng nhập, trả **401** nếu hết phiên. |
| Ngày giờ | Hiện hiển thị nguyên chuỗi backend trả (`dd/mm/yyyy hh:mm`). Ô chọn ngày gửi lên dạng `yyyy-mm-dd`. |
| Tiền | VND là số nguyên; tiền tệ invoice theo trường `currency`. |

---

## 1. Đơn hàng — `features/orders`, `features/order-import`

> **Mã VA bill:** đơn cấp bill trên portal có mã `VA + chi nhánh + 7 số (OrderNumber, MAX+1) + mã nước ISO 2 chữ`, vd `VAHCM6003585US` (TP.HCM = VAHCM, Hà Nội = VAHN, Huế = VAHUE, Bảo Lộc = VABL, Cần Thơ = VACT), lưu ở cột mới `dbo.MaVanDon.VA_Bill`. `Order.branch` (vd "TP.HCM") và `receiver.countryCode` đọc lại từ mã này; `Order.remoteArea` = cột `Remote_Area_FedEx` ghi lúc cấp bill (vd "Fedex (Tier B)", null khi không thuộc VSVX). Mọi trường `bill` / `billCode` trả về mã này; đơn cũ (VA_Bill NULL) trả 7 số. Mọi API nhận mã bill (chi tiết, in, tra cứu) nhận cả `VAHCM6003585US` lẫn `6003585`.


| Method | Path | Trạng thái | Mô tả |
|---|---|---|---|
| GET | `/orders` | Có sẵn | Danh sách có lọc, sắp xếp, phân trang. Ô tìm (`q`, mỗi dòng 1 thẻ `field:giá trị`): so kiểu "chứa" (gõ 1 phần là ra), không phân biệt hoa / thường và dấu tiếng Việt (collation `Latin1_General_100_CI_AI`, 05/11/2026); `all` = mọi nội dung hiện trên dòng (số bill, VA Bill, mã hãng, Ref, người nhận + người liên hệ + SĐT + email + địa chỉ + mã bưu chính + thành phố + bang, nước đến, dịch vụ — gõ được cả "Hãng - Tuyến", tên hàng, tên khách trên đơn). Giới hạn thời gian (01/12/2026, cả chi tiết / hành trình / in / xuất bảng kê / đơn đã xóa và `/vietan/orders`): khách / tài khoản con chỉ đơn tạo trong 6 tháng gần nhất, nhân viên Việt An 3 năm, vai trò Administrator không giới hạn (`SessionUser.isAdministrator`) |
| GET | `/orders/senders?q=SGB` | **Mới** | Người gửi đã dùng ở đơn trước (cùng phạm vi danh sách đơn — tài khoản con chỉ thấy đơn mình tạo), tên công ty **hoặc** người liên hệ chứa `q` (1–100 ký tự, tối đa 20), mới nhất trước, mỗi người gửi (tên + SĐT + địa chỉ lấy hàng) 1 dòng → `[{ company, contact, phone, address, taxId, email, originalShipper, lastUsed }]`. Form tạo đơn: chỉ tài khoản con sửa / gợi ý tên công ty + địa chỉ lấy hàng (tài khoản chính khóa theo hồ sơ). Quyền `shipments.create` |
| GET | `/orders/receivers?q=SEE` | **Mới** | Người nhận khách đã gửi trước đây (từ đơn trong `dbo.MaVanDon`, cùng phạm vi với danh sách đơn — tài khoản con chỉ thấy đơn mình tạo; tài khoản chính / nhân viên Việt An làm thay thêm bill hệ thống cũ `dbo.Orders` chỉ đọc — bill sale / CS book ở phần mềm cũ không có dòng MaVanDon, 11/11/2026), tên công ty chứa `q` (tối đa 20) — không có `q` là sổ địa chỉ (100 người nhận gần nhất); mới nhất trước, mỗi người nhận (tên + điện thoại + địa chỉ 1) 1 dòng → `[{ company, contact, phone, phoneCode, email, taxId, country, city, state, postalCode, address1, address2, address3, iossNo, eoriNo, lastUsed }]`. Quyền `shipments.create` |
| GET | `/orders/:bill` | Có sẵn | Chi tiết 1 đơn (khung "Chi tiết đơn hàng" + "Nhân bản đơn"): `Order` + `shipper { company, contact, tel, address, taxId, email }` + `receiver { company, contact, tel, country, city, postal, state, addr1, addr2, addr3, taxId, email }` + `packages [{ qty, packType, length, width, height, weightKg }]` (cân **1 kiện**, từ MaVanDon_PCS_DIM) + `invoice { currency, exportType, shippingFee, goodsValue, items [{ descEn, descVi, qty, unit, price, amount, hs, origin, package }] }` (từ MaVanDon_ChiTietHang; `package` = số kiện khi đơn khai invoice riêng từng kiện, null = invoice chung) |
| POST | `/orders/import/preview` | Có sẵn | Kiểm tra file Excel tạo đơn (multipart), chưa tạo đơn — trang "Tạo đơn từ Excel" |
| POST | `/orders/import/draft` | Mới | Lưu nháp các dòng hợp lệ của file Excel (multipart như `/orders/import`, 23/11/2026) — mỗi dòng 1 đơn chưa in (`MaVanDon` `Status = 0`, chưa cấp số), xem / sửa / in ở "Đơn nháp & chưa in"; `created` = số đơn nháp, không có `bill` |
| POST | `/orders/import` | Có sẵn | Kiểm tra lại file và tạo đơn cho các dòng hợp lệ (≤ 100), cấp số vận đơn ngay |
| DELETE | `/orders/:bill` | Có sẵn | Hủy đơn (chỉ đơn "Chưa đi") |
| GET | `/orders/:bill/photos` | **Chưa làm** | Ảnh kiện chụp tại kho |
| GET | `/orders/:bill/events` | **Mới** | Hành trình đơn |
| GET | `/orders/print?bills=A,B&doc=&duty=` | Có sẵn | Trang **HTML** in chứng từ cho 1 hoặc nhiều đơn (≤ 100), tự mở hộp thoại in. `duty` (không bắt buộc) = `DDU` \| `DDP`: hình thức chịu thuế khách chọn ở form tạo đơn — frontend chỉ gửi khi in ngay lúc Tạo đơn & in bill; invoice in thêm dòng "Terms of delivery" (không lưu database, in lại sau không có dòng này). `doc`: `bill-a4` | `bill-a4-23` | `bill-a4-23-only` | `invoice`\| `bill-a4-23` \| `invoice` \| `cvck` \| `label-a6`, hoặc nhiều loại ngăn bằng dấu phẩy (VD `bill-a4,invoice,label-a6`) → trang gộp **xếp theo từng đơn** (14/11/2026): đơn 1 vận đơn → shipping mark → invoice → CVCK rồi mới tới đơn 2; các nút như cũ: "In lần lượt tất cả" in theo thứ tự đó (mỗi phần giữ khổ giấy riêng, mark 2 nhãn / tờ A4, vận đơn đã kèm mark thì không in mark lần 2), nút in riêng từng loại in mẫu như in 1 loại. Đơn chứng từ (DOC, `Ten_hang = 'Document'`) không có invoice: bỏ khỏi bản in `invoice`; chỉ xin invoice cho đơn chứng từ → trang báo "không có gì để in". Mẫu theo hệ thống cũ: `invoice` (A4 dọc, 3 bản / đơn — đơn khai invoice riêng từng kiện thì 3 bản / kiện, mỗi tờ chỉ hàng, cân, kích thước của kiện đó, No. of pkgs "1 (Package n/N)", shipping fee in ở kiện 1: SHIPPER, CONSIGNEE, Air waybill No. / Date / No. of pkgs / Weight / Dimensions, bảng hàng tên Anh/ Việt + nhà sản xuất - xuất xứ, HS, số lượng, đơn giá, thành tiền, Reason for Export và lời cam kết), `cvck` (công văn cam kết nội dung hàng xuất), `bill-a4` (A4 ngang, 3 liên + điều khoản; mục 3 có dòng Shipping fee khi đơn có phí, từ 11/11/2026 kèm lại shipping mark 2 nhãn / tờ A4 ngang; `bill-a4-23` = bỏ tờ liên 1 + điều khoản, chỉ liên 2-3 + shipping mark — ô con "Bỏ liên 1" ở In hàng loạt; `bill-a4-23-only` = chỉ liên 2-3, bỏ liên 1 và shipping mark — ô con "Chỉ liên 2-3", 12/11/2026), `label-a6` (khổ A6 105×148 mm: chỉ shipping mark, 1 nhãn / kiện để dán thùng; tự dàn theo khổ giấy máy in — khi in riêng: giấy A6 / nhiệt → 1 nhãn / tờ, giấy A4 → mỗi nhãn đúng nửa tờ A4 (A5), 2 nhãn / tờ A4 ngang, A4 dọc tự xoay ngang). Invoice / bill in dòng Shipping fee chỉ khi đơn có khai phí |
| GET | `/orders/export` | Có sẵn | Bảng kê gửi hàng **.xlsx** (cùng tham số lọc như `GET /orders`; có `page` + `pageSize` → chỉ xuất trang đó, không có → toàn bộ, tối đa 10.000 dòng); tên file ở header `Content-Disposition` |

### GET `/orders` — query

`q, searchField (all|cnee|bill|ref|ct|svc — svc = dịch vụ, cột Dich_Vu), status (all | danh sách wait,fly,nd,ok — nhóm lọc có thể trùng nhau: wait = chưa có ngày gửi, fly = có ngày gửi, nd = chưa có POD, ok = có POD), type (DOC|PACK), fromDate, toDate (yyyy-mm-dd), weightFrom, weightTo, page, pageSize (20|50|100), sortBy (seq|ref|bill|cnee|ct|sent|pod|created), sortDir (asc|desc)`

- `type`: dbo.MaVanDon không có cột loại hàng — DOC là đơn có tên hàng chứa "document", "chứng từ", "hồ sơ" hoặc từ "doc"/"docs"; còn lại là PACK (cùng quy tắc với cột `type` trả về).
- `fromDate`, `toDate`: theo ngày tạo đơn (`CreateDate`), tính cả 2 ngày đầu cuối.
- Tìm `bill` khớp một phần số VA hoặc mã hãng.
- **Thẻ tìm (nhiều giá trị):** `q` gồm nhiều thẻ, **mỗi thẻ 1 dòng** (ngăn bằng ký tự xuống dòng, URL-encode `%0A`), dạng `field:giá trị` với `field` ∈ `all|cnee|bill|ref|ct|svc`. Dòng không có tiền tố hợp lệ dùng `searchField`. Tối đa 200 thẻ.
  - Thẻ **cùng trường** → khớp **bất kỳ** (OR); thẻ **khác trường** → phải khớp **tất cả** (AND).
  - VD người nhận "Uyen" ở Singapore hoặc Mỹ: `q=cnee:Uyen%0Act:Singapore%0Act:United States`.
  - VD dán cả cột bill: `q=bill:6010839%0Abill:6010532`. Từ 2 thẻ `bill` trở lên so khớp **đúng mã** (số VA / mã VA `VAHCM6010839US` / `6010839/2` / mã hãng); 1 thẻ thì tìm 1 phần như cũ.
  - `all` (Tất cả) = các trường của ô chọn: số bill / VA_Bill / mã hãng, số tham chiếu, người nhận (công ty, người liên hệ), nước đến, dịch vụ, + khách của đơn ở `/vietan/orders` (từ 06/11/2026 không còn tìm SĐT, email, địa chỉ, mã bưu chính, thành phố, bang, tên hàng — để nhanh với khách vài trăm nghìn đơn).
  - Mọi trường so không phân biệt hoa thường và dấu tiếng Việt (kể cả đ).
- **Nhiều trạng thái:** `status` là `all` hoặc danh sách ngăn dấu phẩy, VD `status=wait,fly` → đơn có trạng thái thuộc danh sách. Áp dụng cho cả `GET /orders/export`.
- Không lọc chi nhánh: dbo.MaVanDon không có cột chi nhánh.
- `summary.statusCounts` đếm trên kết quả đã lọc (trừ lọc trạng thái) — số trên các tab luôn khớp bộ lọc.

Phản hồi (`OrderListResponse`):

```json
{
  "items": [{
    "id": "ord-1", "seq": 8, "bill": "6156979", "ref": "PO-A100", "connect": "1Z9A8X0312",
    "cnee": "LINEX CO. LTD", "ct": "Singapore", "route": "Chuyên tuyến - Singapore", "branch": "TP.HCM",
    "created": "09/09/2026 09:12", "sent": "09/09/2026", "type": "PACK",
    "st": "wait", "pcs": "1 kiện · 8.0 kg", "content": "CONSOL",
    "pod": { "date": "10/09/2026", "time": "14:20", "signer": "LIM" },
    "photos": 2
  }],
  "total": 8, "page": 1, "pageSize": 20, "totalPages": 1,
  "summary": {
    "statusCounts": { "all": 8, "wait": 2, "fly": 6, "nd": 4, "ok": 4 },
    "totalPieces": 16, "totalWeight": 237
  }
}
```

`summary` tính trên **toàn bộ kết quả lọc (trừ lọc trạng thái)** để số trên tab trạng thái đúng. Nên trả thêm `podEstimate` (dd/mm/yyyy); khi chưa có, frontend tự ước tính theo `TRANSIT_DAYS`.

### GET `/orders/:bill/photos`

```json
{ "data": [{ "url": "https://.../6156979-1.jpg", "caption": "Kiện 1/2 · 8kg", "takenAt": "08/09/2026 10:05" }] }
```

### GET `/orders/:bill/events` (mới nhất trước)

```json
{ "data": [{ "time": "09/09/2026 06:40", "title": "Đến kho nước đến", "location": "Singapore" }] }
```

Đơn đi HUB-EZ (13/11/2026: bill khai thác ở `dbo.Orders` có đại lý `SupplierID` thuộc `HubEz:SupplierIds` — các đại lý LINEX 30 SIN · 113 DXB · 1145 UK · 1154 AU, tra theo `Orders.ConnectAWB`; dự phòng: hub cấu hình `HubEz:Hubs` + `MaVanDon.Bill_Connect`): backend chèn hành trình HUB-EZ (giờ theo HUB-EZ, `location` = nơi HUB-EZ ghi) giữa sự kiện giao hàng và các mốc rời kho / tạo vận đơn. Áp dụng cả `events` của tra cứu công khai `POST /public/tracking`. HUB-EZ lỗi → chỉ hành trình của hệ thống cũ. Trùng ưu tiên database (13/11/2026): đơn đã có hành trình ở `dbo.Order_Tracking` thì dùng luôn, không gọi HUB-EZ; đơn đã có POD thì giữ dòng "Đã giao hàng" của database, bỏ dòng "Delivered" / "Delivery" của hãng.

Hành trình như trang tracking cũ (30/10/2026): bill đã khai thác có dòng `dbo.Orders` (cùng số `OrderNumber`) → ngày gửi = `Orders.OrderDate`
(khi `MaVanDon` chưa có), trạng thái ít nhất "đang vận chuyển", hành trình hãng lấy ở `dbo.Order_Tracking` (`TrackingData` = JSON web cũ lưu đệm
từ API hãng — backend tách mảng sự kiện có thời gian + nội dung + địa điểm; không tách được thì dùng `LastEvent_Date` / `_Content` / `_Location`),
ngày giao dự kiến `EstmateDate`, đã giao khi `DeleveryDate` có / `StatusString` "delivered". HUB-EZ có sự kiện thì ưu tiên HUB-EZ.
Bill chỉ có ở `dbo.Orders` (không có dòng MaVanDon) vẫn tra được ở `POST /public/tracking` (trang MyTracking: chỉ khi `Orders.CustomerID` đúng khách).
Hàng nội địa / chuyên tuyến: hành trình web cũ đã sinh ở `Order_Tracking_NoiDong` (mẫu `Carriers_NoiDong`: ngày = ngày gửi + `SortOrder`, giờ = cột `Time`, chỉ sự kiện đã tới ngày) — gộp chung với hành trình hãng của `Order_Tracking` như trang cũ, xếp theo thời gian, dòng trùng y hệt giữ 1 (13/11/2026; trước dùng thay hẳn nên mất hành trình hãng). Portal chỉ đọc (không gọi API hãng, không gọi proc sinh sự kiện `p_Orders_Tracking_NoiDong_New`): bill chưa ai tra ở trang cũ thì chưa có các dòng này.

### POST `/orders/import/preview` và `/orders/import` — multipart/form-data

| Trường | Bắt buộc | Mô tả |
|---|---|---|
| `file` | có | File **.xlsx** theo mẫu `web/public/templates/Mau_Excel_Tao_Don.xlsx` (sheet `DATA`, dòng 1 tiêu đề, dòng 2 chú thích, dữ liệu từ dòng 3; ≤ 5 MB, ≤ 100 dòng) |
| `service` | không | Dịch vụ mặc định cho cả file (vd `DHL`). Dòng có ghi cột `Service` / `HUB` thì theo dòng (26/11/2026, trước ô trên trang thắng). **Mỗi đơn phải có dịch vụ + hub** (trang hoặc file), tên có trong danh mục `/services/hubs` (không phân biệt hoa thường, ghi vào đơn đúng chữ danh mục) — không thì lỗi ở dòng đó |
| `hub` | khi có `service` | Vd `DHL - Singapore` |
| `branch` | không | Chi nhánh gửi |

Cột file (không phân biệt hoa thường; mẫu mới 11/11/2026 có sẵn 3 dòng kiện, 5 sản phẩm, sheet VÍ DỤ + HƯỚNG DẪN, ô SĐT / mã bưu chính / HS dạng chữ): `Ref_No, Service, Hub, Shipper_att, Shipper_Tel, Shipper_Email, Shipper_Tax, Shipper_Address (5 cột người gửi trống thì theo hồ sơ khách), Cnee_country_Code, Cnee_company, Cnee_contact_name, Cnee_Tel, Cnee_Email, Cnee_TaxID, Cnee_IOSS, Cnee_EORI, Cnee_Postalcode, Cnee_City, Cnee_State, Add1, Add2, Add3, Type (D|P), Description, Currency, Export_Type, Invoice_Value, Shipping_fee`; nhóm kiện `Qty_Pack_n, Pack_Type_n, L_n, W_n, H_n, GW_n` (GW là tổng cân của dòng kiện); nhóm hàng `Product_en_n, Product_vn_n, Manufacturer_n, Org_Country_n, HS_Code_n, Qty_n, Unit_n, Unit_Price_n` (n ≤ 50).

Kiểm tra: bắt buộc theo sheet HƯỚNG DẪN; mã nước 2 ký tự; bang bắt buộc với US/CA/AU; Add1, Add2 ≤ 30 ký tự; Shipper_Address ≤ 60 (thiếu cả file lẫn hồ sơ → lỗi); Description ≤ 150 (như form); Export_Type chỉ GIFT / SAMPLE / OTHER; IOSS / EORI nước EU như form; HS code 6/8/10 chữ số; hàng hoá cần ≥ 1 sản phẩm và đủ D×R×C; chứng từ > 2 kg tự chuyển hàng hoá (cảnh báo). Ref_No trùng trong file hoặc đã có đơn → cảnh báo.

Phản hồi:

```json
{ "success": true, "message": "Đã tạo 2 đơn", "data": {
  "total": 3, "valid": 2, "invalid": 1, "created": 2,
  "rows": [{ "line": 3, "ref": "ABC12345", "type": "PACK", "consignee": "ABC LOGISTICS US", "countryCode": "US", "country": "United States",
    "city": "SAN ANGELO", "pieces": 1, "weightKg": 5, "chargeableKg": 7.2, "value": 100, "currency": "USD", "products": 1,
    "errors": [], "warnings": [], "bill": "90000012" }]
} }
```

`bill` chỉ có ở `/orders/import`. `payload` (23/11/2026) = đơn đọc từ dòng Excel, cùng dạng `payload` của `GET /drafts` — trang dùng cho nút "Xem" chi tiết từng dòng trước khi tạo đơn. Mỗi đơn tạo ra được ghi kèm chi tiết kiện (`dbo.MaVanDon_PCS_DIM`) và dòng hàng (`dbo.MaVanDon_ChiTietHang`). Lỗi cả file (sai định dạng, thiếu cột, quá 100 dòng, chọn dịch vụ mà thiếu hub) → 400 kèm `message`.

---

## 2. Đơn nháp — `features/drafts`, `features/create-order`

| Method | Path | Trạng thái | Mô tả |
|---|---|---|---|
| GET | `/drafts` | Có sẵn | Danh sách đơn nháp & chưa in = dòng `dbo.MaVanDon` có `Status = 0` (tối đa 500, mới trước). `id` = `MaVanDon.ID`; `stt` backend tự tính: `ready` khi đủ người gửi, người nhận (tên, nước, địa chỉ 1), dịch vụ, cân > 0, còn lại `draft`; `payload` dựng lại từ MaVanDon + 2 bảng chi tiết (thông tin không có cột như dịch vụ cộng thêm, DDU/DDP không giữ); `date` dạng `dd/MM/yyyy` |
| POST | `/drafts` | Có sẵn | Lưu đơn mới (nút "Tạo đơn hàng" / "Lưu nháp"): ghi `dbo.MaVanDon` `Status = 0`, `OrderNumber` NULL, `VA_Bill` = tiền tố chi nhánh (vd `VAHN`), kiện / dòng hàng vào 2 bảng chi tiết. MST / CCCD người gửi (`payload.shipper.taxId`, 16/12/2026) sai dạng → 400 `SHIPPER_TAX_INVALID` (nhận trống, MST 10 số, 10 số-3 số, CCCD 12 số, `NN-` + số hộ chiếu, hoặc đúng `TaxCode` hồ sơ khách — `OrderData/ShipperTaxIdRule.cs`; cùng kiểm tra ở `PUT /drafts/:id`, `/drafts/:id/print` và import Excel — lỗi dòng `Shipper_Tax: …`) |
| PUT | `/drafts/:id` | **Mới** | Cập nhật đơn nháp đang sửa (mở từ nút "Sửa") — ghi đè dòng MaVanDon và kiện / dòng hàng; giữ nguyên người tạo. Đơn vừa được in / xóa ở nơi khác → 409 `DRAFT_CHANGED` |
| POST | `/drafts/:id/print` | Có sẵn | In & cấp mã bill cho chính dòng đó: cấp `OrderNumber`, `VA_Bill` đầy đủ, `Status = 1`, ghi VSVX → đơn khóa, chuyển sang Đơn hàng. Chưa đủ thông tin (kiểm tra cùng các ô bắt buộc của form tạo đơn — hub, người gửi / nhận, mô tả hàng, kiện, invoice; `Drafts/PrintReadiness.cs`) → 422 `DRAFT_NOT_READY`, message nêu tên các ô còn thiếu. Khóa dòng (UPDLOCK) trước khi cấp số: 2 người in cùng lúc → người sau nhận 409 `DRAFT_CHANGED`, không cấp số thứ 2. Khách mới CS / quản trị tạo, chưa gán NV kinh doanh (`SessionUser.salesPending`) → 422 `SALES_NOT_ASSIGNED` (19/11/2026) |
| DELETE | `/drafts/:id` | Có sẵn | Xóa hẳn đơn chưa in khỏi `dbo.MaVanDon` cùng kiện, dòng hàng. Đơn vừa được in ở nơi khác → 409 `DRAFT_CHANGED` (không xóa vận đơn đã cấp bill) |

Body POST / PUT (`NewDraft`):

```json
{
  "stt": "ready",
  "cnee": "LINEX CO. LTD", "ct": "Singapore", "service": "Chuyên tuyến - Singapore",
  "branch": "TP.HCM", "ref": "PO-A100", "pcs": "1 kiện · 8 kg", "content": "Váy nữ",
  "payload": { "...": "toàn bộ form CreateOrderValues — xem web/src/features/create-order/schema.ts" }
}
```

`stt`: `draft` = đang làm dở · `ready` = đã khai đủ, chờ in. **Backend phải lưu nguyên `payload`** (cột JSON / NVARCHAR(MAX)) để mở lại đơn sửa tiếp.

`payload.invoice.items[].package` (chuỗi, "" = invoice chung): số thứ tự kiện "1".."N" khi hub nằm trong `PER_PACKAGE_INVOICE_HUBS` (`shared/config/domain.ts` — Chuyên tuyến Úc / EU / Canada), backend ghi vào `MaVanDon_ChiTietHang.Kien`.

`payload.receiver` có thêm `countryCode` (ISO-2), `iossNo`, `eoriNo` (chuỗi, không bắt buộc).
Hai mã chỉ hiển thị / kiểm tra khi nước đến thuộc EU; nguồn danh sách 27 nước dùng chung FE/BE:
`web/src/shared/config/eu-countries.json` (không gồm GB, NO, CH).
IOSS: `^IM\d{10}$`; EORI: `^[A-Z]{2}[A-Z0-9]{1,15}$`. Giá trị trống hợp lệ; sai định dạng ở EU trả 400.
Đổi sang nước ngoài EU: frontend xóa giá trị và lỗi; backend cũng xóa hai mã khỏi payload nháp khi lưu.
Khi cấp bill, hai mã được lưu vào `dbo.MaVanDon.ConsigneeIossNo` / `ConsigneeEoriNo`
(migration `AddReceiverEuTaxNumbers`, hai cột nullable). `GET /orders/:bill` trả hai mã trong `receiver`, cùng `countryCode` cho nước EU.
`POST /drafts/:id/print` gửi body `{ "acceptTerms": true, "termsVersion": "ĐKDV-2026.11" }` (khách đã tick đồng ý Điều khoản dịch vụ trong hộp thoại trước khi in; thiếu / `false` → 422 `TERMS_NOT_ACCEPTED`), trả `{ "message": "...", "billCode": "6156980", "billCodes": ["6156980"] }` (tuyến mỗi kiện 1 bill — Chuyên tuyến AU_AuPost / EU / Canada / UK: đơn N kiện tách thành N bill, `billCodes` N mã, `billCode` = mã đầu). Ngay sau đó frontend mở `GET /orders/print?bills=<billCodes>&doc=bill-a4` để in vận đơn khổ A4 — vì vậy `billCodes` là **bắt buộc**, và bill vừa cấp phải in được ngay.

QR trên mọi liên A4 và shipping mark A4/A6 chứa **số bill thuần** (`OrderNumber`, vd `6179767`), cùng giá trị với mã vạch chính để nhập vào CMS.
QR đen/trắng, giữ vùng trắng chuẩn 4 module và sửa lỗi mức H; số bill dưới QR A4 là link bấm mở tracking.

---

## 3. Danh mục, sổ địa chỉ — dùng trong Tạo đơn

| Method | Path | Trạng thái | Mô tả |
|---|---|---|---|
| GET | `/catalog/categories` | Có sẵn | Nhóm hàng (bảng `dbo.NhomHangHoa`): nhóm yêu thích (của khách hoặc nhóm chung khách đã đánh dấu) trước, rồi nhóm của khách, rồi nhóm chung Việt An — `Category[]` |
| POST | `/catalog/categories` | Có sẵn | Khách thêm nhóm: body `{ name, isFavorite }` → `{ data: Category, message }`. Tên trống **400**, trùng (không phân biệt hoa thường, kể cả nhóm chung) **409** |
| PUT | `/catalog/categories/:id` | Có sẵn | Đổi tên / yêu thích nhóm của khách, body như POST. Nhóm chung hoặc của khách khác **404** |
| DELETE | `/catalog/categories/:id` | Có sẵn | Xóa nhóm của khách (đơn đã khai nhóm này giữ nguyên) |
| PUT | `/catalog/categories/:id/favorite` | **Mới** | Đánh dấu / bỏ yêu thích, body `{ isFavorite }` → `{ message }`. Được cả nhóm chung (lưu riêng cho khách trong `dbo.MatHangKhachHang`, Loai = `NHOM`); nhóm của khách cập nhật `NhomHangHoa.Yeu_Thich`. Không thấy nhóm **404** |
`Category`: `{ id, name, isFavorite, isOwn, suggestions: [{ en, vi, hs }] }` — `isOwn = false` là nhóm chung Việt An (`CustomerID` NULL), chỉ đọc.

| GET | `/catalog/addon-fees` | **Chưa làm** | Biểu phí tùy chọn dịch vụ: `AddonFee[]` = `{ name, fee: number \| null, currency, unit, note? }`. `name` khớp tên tùy chọn trên form (vd "Đóng gói hộ"); `currency` = `"%"` khi tính theo % (`unit` vd "giá trị hàng"); `fee` null = chưa có giá. Chưa có endpoint (404/501) → form hiện "Đang cập nhật" |
| GET | `/catalog/products` | Có sẵn | Thư viện mặt hàng của khách: `SavedProduct[]` — lấy từ các dòng hàng đã khai trong `dbo.MaVanDon_ChiTietHang` (đơn của khách), mỗi mặt hàng 1 dòng, đơn giá lần gần nhất. Mặt hàng yêu thích đứng đầu, mặt hàng khách đã xóa không trả về. `SavedProduct.id` = khóa mặt hàng (SHA-256 hex 64 ký tự của tên EN/VN, HS, xuất xứ, đơn vị, nhà sản xuất — không phân biệt hoa thường); `isFavorite`. Nhân viên Việt An làm **khách mới** (20/11/2026): mặt hàng của mọi khách trong phạm vi nhân viên (sale: khách mình phụ trách; quản trị / CS: mọi khách), tối đa 30 mặt hàng, `?q=` tìm theo tên EN / VN / mã HS; làm thay khách cũ thì như khách. |
| PUT | `/catalog/products/:id/favorite` | **Mới** | Đánh dấu / bỏ yêu thích mặt hàng, body `{ isFavorite }` → `{ message }` (bảng `dbo.MatHangKhachHang`, Loai = `SP`; nhân viên Việt An: Loai = `SP_NV`, CustomerID = `USERS.ID` — yêu thích riêng từng nhân viên, 20/11/2026). Khóa sai định dạng **400** |
| DELETE | `/catalog/products/:id` | **Mới** | Xóa mặt hàng khỏi thư viện — chỉ ẩn (`Da_Xoa = 1`), dòng hàng trong đơn cũ giữ nguyên. |
| POST | `/catalog/products` | Không làm | Mặt hàng tự vào thư viện khi đơn được cấp bill (ghi `MaVanDon_ChiTietHang`) — bảng không có cột khách nên không lưu riêng được |
| POST | `/invoices/import` | **Mới** | Đọc file Excel mẫu invoice (`/templates/Mau_Import_Invoice.xlsx`, multipart `file` ≤ 5 MB) → `{ data: { items: InvoiceItem[], skipped: string[] } }`; không lưu. Cột: STT, Product_en (bắt buộc, ≤ 170), Product_vn (≤ 170), Description = nhà sản xuất (≤ 300), Country (≤ 50, trống = VN), HS_Code, Quantyti (> 0, số nguyên với PCS/SET/BOX/BAG), Unit (trống = PCS), Unit_Price (≤ 2 số lẻ); dòng 2 chú thích bỏ qua; tối đa 49 dòng. Dòng lỗi vào `skipped` dạng "Dòng 5: lý do". Sai mẫu / không đọc được → 400 |
| GET | `/catalog/hs-lookup?country=US&q=&mode=catalog` | Có sẵn | Tra mã HS theo nước nhập khẩu. Nguồn theo cấu hình backend `HsLookup:Source`: `website` (mặc định, 05/11/2026) = backend gọi API trang https://vietanexpress.com/tra-hs-code (`HsLookup:WebsiteApiUrl` = `…/wp-json/vae-hscode/v1/`; `mode=verified` → `products`, `catalog` → `tariff`; `GB` gửi thành `UK`; cache 10 phút; website lỗi → 500) — máy chủ chưa có bảng mã HS; **`mode=catalog` của `US` / `GB` (05/11/2026) đọc thẳng biểu thuế chính thức** khi `HsLookup:OfficialTariff` = true (mặc định): Mỹ = API công khai hts.usitc.gov (`HsLookup:UsTariffApiUrl`; tra chữ: `search?keyword=` lấy tối đa 4 nhóm 4 số có mô tả chứa đủ từ khóa (bỏ chương 98/99) rồi `exportList?from=&to=&format=JSON` từng nhóm để dựng đủ cấp cha theo `indent`; tra số ≥ 4 chữ số: `exportList` của nhóm, lọc đầu mã; `unit` = cột units), Anh = API UK Trade Tariff (`HsLookup:UkTariffApiUrl`; tra chữ: `search?q=` lấy mã `declarable` + `ancestor_descriptions` bỏ cấp chương, khớp đúng nhóm thì `headings/{4 số}`; tra số: `headings/{4 số}` dựng cấp cha theo `parent_sid`, không có `unit`); tra chữ xếp dòng có từ khóa ở tên dòng / phân nhóm lên trước; cache theo `CacheMinutes`; API đó lỗi / quá `TimeoutSeconds` thì tự dùng nguồn `Source` (ghi log cảnh báo); Úc chưa có API công khai (ABF chỉ có trang web, API cổng FTA của DFAT phải xin quyền) → vẫn theo `Source`; `database` = `dbo.Catalog_HsCode` (bảng người dùng tạo và nạp dữ liệu, portal chỉ đọc; quy tắc tìm dưới đây áp cho nguồn này, nguồn website do plugin tự tìm). Mặt hàng đã xác minh chưa có mã của nước → `nationalCode: null`. `country`: `US` (HTSUS) \| `GB` (UK Tariff, khớp cả dữ liệu ghi `UK`) \| `AU` (ABF) \| `ALL` (Quốc tế, 03/12/2026 — mã HS 6 số dòng `CountryCode = 'ALL'` của `dbo.Catalog_HsCode`, luôn đọc bảng dù `Source` = `website`, luôn tra toàn danh mục; chưa có bảng → `[]`; frontend chọn sẵn khi nước đến khác Mỹ / Anh / Úc); `q` ≥ 2 ký tự: toàn số (cho phép dấu chấm / khoảng trắng) → so đầu `NationalCode`, còn lại → mọi từ phải có trong `NameVi` / `NameEn` / `NationalDescription` (không phân biệt hoa thường và dấu: `xoai say` khớp `Xoài sấy`); `mode`: `catalog` (toàn biểu thuế) \| `verified` (mặc định, chỉ `IsVerified = 1`). → `{ data: [{ nameVi, nameEn, hs6, nationalCode, nationalDescription, unit, note, isVerified, path: string[] }] }`, tối đa 50 dòng, đã xác minh trước rồi theo mã. `path` = các cấp cha tách từ mô tả US / AU dạng `A > B > tên dòng`; chữ đã bỏ thẻ HTML / `&#160;`. Dữ liệu AU lấy về có lỗi: mã lẫn `?` (`?0805.40.00.26`) và đuôi `.160` được làm sạch khi trả; dòng không có mã HS (chú thích lấy nhầm) bị ẩn; đơn vị `..` = không có. Không trả thuế suất (`DutyRate`). Sai nước / từ khóa quá ngắn → `data: []` |
| GET | `/invoices/recent?limit=20` · `?q=` | Có sẵn | Invoice đơn gần đây (`limit` mặc định 20, tối đa 200 — "Xem thêm"; từ `MaVanDon_ChiTietHang` + bill phần mềm cũ `dbo.Orders` của khách, trừ tài khoản con; `mine=true&q=` khách tìm theo mã bill / AWB / tên người nhận — 02/12/2026) để chép lại: `{ bill, cnee, date, currency, items: SavedProduct[], customer? }[]`. `q` (nhân viên Việt An, ≥ 2 ký tự, 20/11/2026): tìm theo mã bill / AWB hoặc mã / tên khách trong phạm vi nhân viên (sale: khách mình phụ trách), cả bill phần mềm cũ (`dbo.Orders` + `dbo.Order_ChiTietHang`), `limit` bill mới nhất (mặc định 20, tối đa 200 — nút "Xem thêm invoice cũ hơn" tăng 20, 02/12/2026); `all=true` (nhân viên làm khách mới, 02/12/2026): không cần `q` — invoice mới nhất của mọi khách trong phạm vi, `customer` = "mã — tên khách"; tài khoản khách gửi `q` → `[]` |
| GET | `/geo/countries` | Có sẵn | Quốc gia + mã điện thoại: `[{ code: "US", name: "United States", dialCode: "+1" }]` (backend lấy từ world-countries, cache 1 ngày) |
| GET | `/geo/postal/:countryCode/:postalCode` | Có sẵn | Mã bưu chính → `{ countryCode, postalCode, city, state, stateCode, places: [{ city, state, stateCode, area }] }` — `city/state/stateCode` = nơi đầu tiên; `places` = mọi nơi khác nhau dùng chung mã (tối đa 20): nhiều thành phố thì form không tự điền, khách chọn; `area` = khu phố / bưu cục nhỏ hơn thành phố (Mexico: colonia, thành phố = municipio adminName2; Ấn Độ: locality, thành phố adminName2 — bang Delhi adminName3 "New Delhi", bỏ "NA" (20/11/2026)), null ở nước khác (backend tra GeoNames postalCodeLookupJSON maxRows=30, ~100 nước, nhận cả mã đầy đủ như `SW1A 1AA`; tài khoản GeoNames chỉ ở cấu hình backend `GeoNames:Username`); không tìm thấy / chưa hỗ trợ / nguồn tạm lỗi → 404 |
| GET | `/geo/postal-search?country=MX&q=1609` | **Mới** | Gợi ý mã bưu chính khi khách gõ (`q` ≥ 2 ký tự): mã bắt đầu bằng `q` (GeoNames postalCodeSearchJSON `postalcode_startsWith`, tối đa 15 dòng, cache 1 ngày); không có mã nào bắt đầu như vậy → tra đúng mã như `/geo/postal` → `[{ postalCode, city, state, stateCode, area }]` (cùng quy tắc `places`). Nguồn lỗi / nước sai → `[]`. Form hiện `"16090, Barrio San Pedro-Xochimilco"` (area-city) và `"16090, Xochimilco"`; chọn → điền mã + thành phố, không điền tỉnh / bang |
| GET | `/geo/remote-areas?country=US&postal=10001&city=New York` | **Mới** | Vùng sâu vùng xa (VSVX / ODA): tra bảng `dbo.VungXauVungXa` của hệ thống cũ theo mã nước ISO + mã bưu chính (khoảng Begin–End, so phần đầu mã; Anh theo vùng / quận / khu) + thành phố (dòng có thành phố phải trùng, không phân biệt hoa thường / dấu) → `[{ carrier, tier }]` (`tier` = cột To Parcel Services, vd "Tier A" của FedEx; null khi trống / "No"). Mỗi nước cache 1 ngày. Không thuộc vùng nào / chưa có bảng → `[]`. Form hiện "Khu vực thuộc VSVX của: Fedex (Tier A), UPS" |
| GET | `/services/hubs` | **Mới (06/11/2026)** | Danh mục hãng / dịch vụ → hub của hệ thống cũ: `dbo.TGroupBaseCode` dòng `ParentID = 21` (hãng, theo `SortOrder`) + `dbo.TBaseCode` cùng `GroupID` (hub `Name`, mã ngắn in bill `Option2`) → `[{ carrier, hubs: [{ name, code? }] }]`, đúng chữ danh mục (`MaVanDon.Dich_Vu` = `"carrier\|name"` — proc in bill cũ / CMS khớp theo chuỗi). Cache 10 phút. Chưa có 2 bảng / lỗi → `[]`, frontend dùng danh sách dự phòng `shared/config/domain.ts`. Quyền `shipments.view` |
| GET | `/geo/addresses?country=US&q=123 Main&postal=78701` | **Mới** | Gợi ý địa chỉ khi khách gõ ô Địa chỉ 1 (backend gọi Geoapify Address Autocomplete, lọc theo nước, tối đa 6 dòng, cache 1 ngày; `postal` không bắt buộc — đã nhập mã bưu chính thì ghép vào chữ tìm để địa chỉ đúng vùng lên đầu, không có kết quả thì tìm lại không kèm mã; key chỉ ở cấu hình backend `Geoapify:ApiKey`) → `[{ label, address1, city, state, stateCode, postalCode, countryCode }]`. `q` dưới 3 ký tự, nước sai, chưa cấu hình key hoặc nguồn tạm lỗi → `[]`. `address1` rỗng khi gợi ý chỉ tới cấp thành phố / mã bưu chính |
| GET | `/addresses/senders` | **Chưa làm** | Hồ sơ người gửi: `{ id, n (tên), c (liên hệ), t (điện thoại), d (địa chỉ) }` |
| — | `/addresses/receivers` | **Bỏ** | Sổ địa chỉ người nhận lấy từ đơn cũ: `GET /orders/receivers` (không có `q`) — không lưu sổ riêng |

`SavedProduct`: `{ id?, descEn, descVi, manufacturer, origin, hs, unit, price }` (tất cả chuỗi).

Nên làm thêm (hiện khai tĩnh ở `shared/config/domain.ts`): `GET /services/hubs` (hãng → danh sách hub), `GET /addresses/countries`, `GET /branches`, `GET /services/limits` (giới hạn kích thước theo hãng — hiện ở `create-order/lib/carrier-limits.ts`).

---

## 4. Giá & gợi ý dịch vụ — `features/pricing`

| Method | Path | Trạng thái | Mô tả |
|---|---|---|---|
| POST | `/rates` | **Chưa làm** | So sánh giá. Cũng được gọi khi bấm "Tạo đơn" để kiểm tra phụ phí |
| GET | `/services` | **Chưa làm** | Danh sách dịch vụ & bảng giá |
| POST | `/services` | Không dùng | Portal khách không nhập / sửa bảng giá — Việt An quản lý nội bộ |
| DELETE | `/services/:id` | Không dùng | Như trên |

`POST /rates` body: `{ country, weight, length?, width?, height?, type: "DOC"|"PACK" }` → `{ "rates": ServiceQuote[] }`
`ServiceQuote`: `{ name, zone, chargeableWeight, volumetricWeight, baseFare, fscFee, surcharges, hasSurcharge, vatFee, totalFare, eta }`.

`ShippingService`: `{ id, name, account, fsc (0.28 = 28%), vat, eta, effFrom, effTo (yyyy-mm-dd), zones: string[], zmap: { [country]: zoneNo }, dz, price: { [zoneNo]: number[140] }, over70: { [zoneNo]: number }, sur: SurchargeRule[] }`.
`price[zone]` là 140 mốc 0.5kg → 70kg. `SurchargeRule`: `{ wFrom, wTo, dFrom, dTo, gFrom, gTo, fee }` — ô rỗng `""` = không giới hạn.
Gợi ý bảng SQL: `Services`, `ServiceZones`, `ServiceCountryZones`, `ServicePrices (serviceId, zoneNo, stepIndex, price)`, `ServiceSurcharges`.

---

## 5. E-commerce — `features/ecommerce`

| Method | Path | Trạng thái | Mô tả |
|---|---|---|---|
| GET | `/ecom/orders?scope=&src=&q=` | Có sẵn | Đơn E-commerce (`dbo.DonTMDT`, không liên quan `MaVanDon`). `scope`: `inbox` = tab Đơn hàng của trang E-commerce (chưa xác nhận), `mine` = trang **Đơn hàng E-com** `/ecommerce/orders` trên menu Dịch vụ & Bán hàng (đã xác nhận gửi), trống = tất cả. Lọc theo nguồn & từ khóa; mới nhất trước, tối đa 500 |
| POST | `/ecom/manual` | Có sẵn | Lưu 1 đơn nhập tay vào `dbo.DonTMDT`, **vào thẳng trang Đơn hàng E-com** (đã xác nhận). Body `NewManualEcomOrder` dưới; `source` ∈ manual, tiktok, shopee, lazada, amazon, ebay, etsy, woocommerce → `{ data: EcomOrder, message }`. Trùng mã đơn cùng nguồn → 409 |
| POST | `/ecom/import-csv` | Chưa làm | `{ "csv": "<nội dung file>" }` → `{ message, importedCount, errors: [{ row, message }] }` theo mẫu 70 cột `public/templates/VietAn_Ecom_Import_Template.csv`. Frontend đang để trong `PENDING_ENDPOINTS` (hiện "đang hoàn thiện") |
| POST | `/ecom/orders/confirm` | Có sẵn | `{ ids }` → `{ message, count }`. Xác nhận gửi → sang trang Đơn hàng E-com (cột `Ngay_Xac_Nhan`). Đơn thiếu trường bắt buộc (tên, địa chỉ + nước, SĐT, sản phẩm) bị bỏ qua và nêu trong `message`. Đồng bộ lại không ghi đè đơn đã xác nhận |
| POST | `/ecom/orders/unconfirm` | Có sẵn | `{ ids }` → `{ message, count }`. Trả đơn đã xác nhận (chưa có bill) về tab Đơn hàng của trang E-commerce |
| POST | `/ecom/orders/delete` | Có sẵn | `{ ids: string[] }` (≤ 500) → `{ message, deletedCount }`. Xóa mềm đơn chưa gửi (cột `Ngay_Xoa`); đơn đã xác nhận gửi hoặc đã có bill không xóa được và được giữ lại. Đơn sàn đã xóa không bị đồng bộ tạo lại; nhập lại file export có đơn đó thì khôi phục |
| PUT | `/ecom/orders/:id` | Có sẵn | Sửa đơn chưa có bill: `{ receiver: { name, company, phone, email, address1, address2, city, state, postal, countryCode }, kg, products: [{ name, sku, qty, fobPrice, sellingPrice, hsCode }], service, hub, branch, note }` → `{ data: EcomOrder, message }`. Đã sửa thì đồng bộ / nhập lại từ sàn không ghi đè. Đã có bill → 422 |
| POST | `/ecom/webhook/:platform` | Có sẵn | Sàn đẩy đơn vào (không do frontend gọi) |
| ~~POST~~ | ~~`/ecom/labels`~~ | Không dùng | In nhãn dán kiện A6, phiếu đóng gói A4, bảng kê giao hàng A4 tạo ngay trên trình duyệt từ dữ liệu `GET /ecom/orders` (`features/ecommerce/lib/print-docs.ts`, mã vạch Code 128 theo mã đơn shop) — backend không cần endpoint in |
| GET | `/ecom/settings` | **Chưa làm** | `EcomSettings` |
| PUT | `/ecom/settings` | **Chưa làm** | Cập nhật một phần `EcomSettings` → trả bản đầy đủ |
| POST | `/ecom/settings/api-keys/regenerate` | **Chưa làm** | `{ env: "production"\|"sandbox" }` → `EcomSettings` |
| POST | `/ecom/settings/webhook/test` | **Chưa làm** | Gửi sự kiện thử tới URL webhook |

`NewManualEcomOrder`: `{ ref, source, cnee, phone, email?, ct, countryCode?, postal, city, state, address, kg, products: [{ name, sku, qty, fobPrice, sellingPrice }] }` — chỉ các trường đơn sàn nào cũng có (bắt buộc: ref, cnee, phone, ct, address, ≥ 1 sản phẩm); `kg` = 0 nếu Việt An cân. Dịch vụ / hub / chi nhánh / mã HS / khai hải quan do Việt An bổ sung khi nhận hàng.
`ct` là tên nước tiếng Anh lấy từ `GET /geo/countries`, `countryCode` là mã ISO 2 ký tự (trống khi danh sách nước tạm lỗi). Form tự điền `city`, `state` từ `GET /geo/postal` (GeoNames), hoặc `addr1`, `city`, `state`, `postal` khi khách chọn 1 gợi ý của `GET /geo/addresses` (Geoapify); khách vẫn sửa được.
`EcomOrder` (GET /ecom/orders, POST /ecom/manual): `{ id, src, ref, bill, cnee, ct, items, kg, st, note?, products?: [{ name, sku, qty, fobPrice, sellingPrice, hsCode? }], createdAt: "dd/MM/yyyy HH:mm", value?, currency?, receiver?: { name, company, phone, email, address1, address2, city, state, postal, countryCode, country }, service?, hub?, branch?, issues: string[] (trường bắt buộc còn thiếu trước khi xác nhận gửi: tên, địa chỉ / nước, SĐT, sản phẩm — cân nặng, mã HS, chữ Latin không bắt buộc), editable, confirmed, confirmedAt, deletable }` — `deletable` = đơn nhập tay / file chưa gửi; đơn đồng bộ từ shop đã kết nối không xóa trong portal (hủy / hoàn tất trên sàn), đồng bộ luôn hiện lại đơn đó kể cả đơn từng bị xóa.
`EcomSettings`: `{ apiKeys: [{ env, key }], webhookUrl, webhookEvents: ("created"|"picked_up"|"departed"|"delivered"|"exception")[] }`. Trên giao diện, phần API key / webhook nằm trong mục thu gọn "Dành cho lập trình viên" ở tab Kết nối.

### 5.1 Kết nối sàn qua OAuth (TikTok Shop) — tab `?tab=connect`

Tích hợp Shopify đã gỡ (tháng 10/2026). Hiện chưa có adapter kênh nào: `stores/connect` và `stores/:id/sync` luôn trả 422 `ECOM_CHANNEL_UNAVAILABLE`.

Nghiên cứu sàn và thiết kế backend: `docs/ECOM_INTEGRATION.md`.

| Method | Path | Trạng thái | Mô tả |
|---|---|---|---|
| GET | `/ecom/stores` | Có sẵn | `{ data: StoreConnection[] }` của khách đang đăng nhập |
| POST | `/ecom/stores/connect` | Có sẵn (mọi kênh trả 422 "chưa hỗ trợ") | `{ platform: "tiktok", shopDomain?, region?: "global"\|"us" }` → `{ authorizeUrl }` khi có adapter. Backend tạo `state` ngẫu nhiên gắn với khách (hết hạn 10 phút); frontend chuyển trình duyệt sang `authorizeUrl` |
| GET | `/ecom/oauth/tiktok/callback` | **Mới** | TikTok Shop redirect về với `code`, `state`: đổi token, lấy `shop_cipher`, rồi **302** về `/ecommerce?tab=connect&connected=tiktok` hoặc `&error=<thông báo>` |
| POST | `/ecom/stores/:id/sync` | Có sẵn (422 "chưa hỗ trợ") | Kéo đơn mới từ sàn vào `dbo.DonTMDT` → `{ message, importedCount }`; token hết hạn tự làm mới, không làm mới được → 422 + trạng thái `expired` |
| DELETE | `/ecom/stores/:id` | Có sẵn | Xóa token, ẩn shop khỏi danh sách → `{ message }` |
| POST | `/ecom/webhook/tiktok` | **Mới** | TikTok Shop đẩy sự kiện (đổi trạng thái đơn, hủy, thu hồi ủy quyền). Kiểm chữ ký header `Authorization` |

`StoreConnection`: `{ id, platform: "tiktok" (hoặc "shopify" với kết nối cũ trước khi gỡ tích hợp), shopName, shopDomain?, region?, status: "active"|"expired"|"error"|"revoked", connectedAt, lastSyncAt?, lastError? }`.
Token sàn (access/refresh) **chỉ lưu ở backend** (mã hóa), không bao giờ trả về frontend.
`state` OAuth tự chứa và ký HMAC (mã khách, shop, domain portal, hạn 10 phút), kèm cookie nonce `vae_ecom_oauth` (SameSite=Lax, path `/api/v1/ecom/oauth`) — cookie đăng nhập là SameSite=Strict nên không đi kèm callback từ sàn. URL callback ghép từ domain portal khách đang dùng (X-Forwarded-Host của proxy Vercel, chỉ nhận domain trong `Company:PortalUrl` / `Cors:AllowedOrigins`); mỗi domain phải khai trong danh sách redirect URL của app trên sàn.
Đơn nhận từ sàn xuất hiện trong `GET /ecom/orders` với `src` = `tiktok`…; kết nối luôn **tự nhận đơn mới** (webhook + nút Đồng bộ). **Chưa làm:** đơn E-com xác nhận gửi chưa được cấp bill (`dbo.MaVanDon`) và chưa tự đẩy mã tracking lên sàn (`fulfillmentCreate`) — dự kiến khi nối luồng E-com → cấp bill.
Chủ shop thu hồi ủy quyền → kết nối chuyển `status: "revoked"` (frontend hiện "Shop đã gỡ ứng dụng", nút ủy quyền lại).

---

## 6. Hỗ trợ & sự cố, Thông báo

| Method | Path | Trạng thái | Mô tả |
|---|---|---|---|
| GET | `/troubles` | **Mới** | `{ data: SupportTicket[] }` — 200 yêu cầu cập nhật gần nhất; tài khoản con chỉ thấy yêu cầu mình gửi. `SupportTicket` = `{ id: "TRB-12", kind: "ho_tro" \| "gop_y" (yêu cầu cũ có thể là "su_co"), bill (trống nếu không gắn vận đơn), cnee, ct, type (vấn đề), subject (null), lv, desc (nội dung khách gửi ban đầu), req, contact, date, status, updatedAt, thread: [{ from: "cs" \| "customer", at, text }] }`. Mỗi yêu cầu = 1 dòng bảng cũ `dbo.TContact` như form "Yêu cầu" của Bill Online cũ (`FormType` "Portal - Hỗ trợ" / "Portal - Góp ý"; dòng cũ "Portal - Sự cố"; `Status` 0 mới · 1 đang xử lý · 2 chờ khách · 3 đã xử lý), Trao đổi CS ↔ khách nối vào cuối `TContact.Content`, mỗi lần 1 đoạn `\n\n--- CS Việt An · dd/MM/yyyy HH:mm\n<nội dung>` hoặc `--- Khách phản hồi · …` (phần mềm cũ mở yêu cầu cũng đọc được; dòng `---` người dùng gõ được đổi thành `—`); không có bảng riêng, không gửi thông báo. Portal **không** đọc / ghi `Order_Trouble` (sổ theo dõi đơn trễ nội bộ của nhân viên). Quyền `account.troubles` (tài khoản con luôn có) |
| POST | `/troubles` | **Mới** | `multipart/form-data`: `kind` (`ho_tro` mặc định = hỗ trợ & sự cố gộp 1; `su_co` cũ cũng nhận như `ho_tro` / `gop_y`), `bill?`, `cnee?`, `ct?`, `type`, `subject?`, `lv?` (`low`\|`mid`\|`high`), `desc` (10–4000), `req?`, `contact?`, `file?` (≤ 10 MB: ảnh, PDF, Excel, CSV, Word; chỉ gửi kèm email về hộp thư Việt An, không lưu database — `Content` ghi thêm tên tệp) → `{ data: SupportTicket, message }`. **Hỗ trợ & sự cố:** bắt buộc `type` (vấn đề → `KeyWord`); `contact` không bắt buộc (23/11/2026 — form không còn ô Liên hệ, gửi SĐT / email theo tài khoản); `bill` không bắt buộc — có thì phải là vận đơn của khách (VA Bill, số VA hoặc mã hãng; không có → 400 `TROUBLE_BILL_NOT_FOUND`), ghi `Des01`, `cnee` / `ct` trống thì lấy từ vận đơn; `subject` trống → `Title` = vấn đề; `lv` → `Des02`. **Góp ý:** `desc` + `type` ∈ "Chỉnh sửa phần mềm" / "Cập nhật thông tin" / "Góp ý nâng cấp" / "Khác" (đúng 4 mục form "Yêu cầu" của Bill Online cũ; lưu như form cũ: `KeyWord` = "Feedback", `Title` = loại góp ý; trống → "Khác"; giá trị khác → 400 `TROUBLE_FEEDBACK_TOPIC`). `req` trống → tên đăng nhập. Gửi email báo về hộp thư nhận (ở nền, kèm tệp). Sửa thông tin người gửi = vấn đề "Sửa thông tin người gửi" (CS sửa ở phần mềm cũ) |
| POST | `/troubles/:id/reply` | **Mới** | `{ text }` (1–4000) → `{ data: SupportTicket, message }`. Khách nhắn tiếp ở trạng thái nào cũng được (06/11/2026, như chat; yêu cầu `new` giữ `new`, còn lại → `doing`): nối đoạn `--- Khách phản hồi · …` vào `TContact.Content`, chuyển `Status` = 1 (đang xử lý — vẫn ở "Chưa xong"), gửi email báo hộp thư Việt An. Chỉ yêu cầu của khách (tài khoản con: yêu cầu mình gửi). Quyền `account.troubles` |
| WS | `/live/support` | **Mới** (04/11/2026) | Hub SignalR thời gian thực của Hỗ trợ & góp ý — cần đăng nhập (cookie như API; chưa đăng nhập → 401 ở `/live/support/negotiate`). Máy chủ phát event `support` với tham số = mã yêu cầu (`"TRB-12"`) mỗi khi yêu cầu được tạo (khách gửi / lời nhắn trang chủ), khách trả lời, CS trả lời hoặc đổi trạng thái (`/troubles`, `/troubles/:id/reply`, `/troubles/manage/:id/reply`, `/admin/troubles/:id/reply`). Chỉ gửi mã, **không** gửi nội dung — trình duyệt nhận được thì tải lại `GET /troubles` (khách) / `GET /troubles/manage` (nhân viên Việt An). Nhóm nhận: mọi phiên của khách sở hữu yêu cầu (tài khoản chính, tài khoản con, nhân viên Việt An đang làm thay) + mọi nhân viên Việt An đăng nhập portal. Client không gọi hàm nào. CS sửa thẳng ở phần mềm cũ thì không có tín hiệu — trang tự tải lại mỗi 60 giây. IIS chưa bật WebSocket thì SignalR tự dùng SSE / long polling; CSP frontend `connect-src` cần `ws://` / `wss://` của tên miền API |
| GET | `/notifications` | **Mới** | 50 thông báo khách thấy (ghim trước, rồi theo giờ đăng) → `{ data: [{ id, imp, pin, unread, kind, title, date: "dd/MM/yyyy HH:mm", body, link, items }], unreadCount }`. `kind`: `notice` (Việt An đăng) / `support` (cập nhật hỗ trợ & sự cố gửi riêng khách, `dbo.TThongBao.CustomerID`). `items`: các tin `[{ title?, body, images: string[], link?, detail? }]` — `body` / `detail` là chữ thường hoặc HTML có định dạng (chỉ thẻ `p div br b strong i em u span ul ol li`, `style` chỉ `color` hex/rgb, `font-size` 10–40px, `font-weight`, `font-style`, `text-decoration`; backend đã lọc, frontend lọc lại khi hiện); nút "Xem chi tiết" mở `link` hoặc mở popup `detail` (chỉ 1 trong 2) — `images` là tên tệp, đọc ở `GET /public/notifications/images/:name`; `items` trống = thông báo cũ / hỗ trợ chỉ có `body` + `link`. `body` luôn có bản chữ tóm tắt. `imp: true` hiện popup khi mở portal; `pin: true` nằm nhóm "Đã ghim". Khách thấy: thông báo riêng của mình + thông báo **đã đăng** (`Trang_Thai` 1), đã tới giờ đăng (`Ngay_Dang`), chưa hết hạn (`Ngay_Het_Han`), gửi tới khách — mọi khách / đúng loại khách (`TCustomer.CustomerTypeID` thuộc `Loai_Khach`) / có trong cột `TThongBao.Khach_Nhan` (",id,"). Quyền `account.notifications` (tài khoản con luôn có). Đã đọc lưu riêng từng tài khoản (chính / con) ở `dbo.TThongBao_DaDoc` |
| GET | `/notifications/popup` | **Mới** | Thông báo popup nhân viên soạn ở CRM (Nội dung › Thông báo popup) → `{ show, html }`. Chỉ đọc 2 dòng bảng cũ `dbo.TConfig`: `ThongBao_Show` (`ConfigValue` "1" = hiện) và `ThongBao_NoiDung` (HTML gốc). `show` false hoặc nội dung trống → `{ show: false, html: null }`; DB không có `TConfig` cũng vậy. `html` chưa lọc — frontend lọc (giữ định dạng, `a href` http/https/mailto/tel/đường dẫn gốc, `img src` http/https/đường dẫn gốc như `/UserFile/editor/images/…`) (ảnh / link đường dẫn gốc ghép tên miền site cũ `VITE_LEGACY_SITE_URL`, mặc định `https://vietanexpress.com.vn`) rồi hiện popup khi vừa đăng nhập hoặc mở lại tab / trình duyệt — F5 không hiện lại; nội dung đổi thì hiện lại. Hiện trước, đóng xong mới tới popup tin quan trọng của portal. Quyền `account.notifications` |
| POST | `/notifications/:id/read` | **Mới** | Đánh dấu đã đọc → `{ message }`; không có → 404 `NOTIFICATION_NOT_FOUND` |
| POST | `/notifications/mark-all-read` | **Mới** | Đánh dấu đã đọc 50 thông báo mới nhất → `{ message }` |
| GET | `/public/notifications/images/:name` | **Mới** | Không cần đăng nhập (email cũng tải ảnh). Ảnh của tin trong `Upload/ThongBao` (tên = SHA-256 + `.jpg`/`.png`/`.webp`), cache một năm; không có → 404 |

`SupportTicket`: `{ id, bill, cnee, ct, type, lv, desc, req, contact, date, status: "new"|"doing"|"waitc"|"done", reply? }`. Nên chuyển `reply` thành danh sách tin nhắn `messages: [{ from: "customer"|"cs", text, at }]` — frontend sẽ đổi sang hiển thị hội thoại.

---

## 7. Tài khoản & hỗ trợ

### 7.1 Tài khoản chính (admin) và tài khoản con của nhân viên

- **Tài khoản chính** = login ở `dbo.TCustomer` (`accountType: "customer"`, `isAdmin: true`): nhận mọi quyền của khách,
  gồm 2 quyền chỉ admin có: `account.staff` (quản lý nhân viên) và `account.mytracking` (cấu hình MyTracking).
- **Tài khoản con** (`accountType: "staff"`, `isAdmin: false`) là người liên hệ có tên đăng nhập trong bảng cũ `dbo.TCustomer_NguoiLienLac` (`TinhCach` = tên đăng nhập, `Mo_Ta` = mật khẩu lưu như hệ thống cũ; tài khoản tạo trước khi chuyển bảng còn mã băm PBKDF2 vẫn đăng nhập được; `DELETE` chỉ gỡ đăng nhập, giữ dòng người liên hệ):
  đăng nhập cùng `POST /auth/login` (thử `dbo.TCustomer` trước, không khớp thì thử tài khoản con), JWT có thêm claim `staff_id`,
  `customer_id` là khách cha. **Không phân quyền riêng từng người** (từ 29/10/2026, bỏ cột `Quyen`): nhân viên có mọi quyền của khách
  trừ `account.staff`, `account.mytracking`, `account.password`.
  `SessionUser` của tài khoản con: `companyName`, `address`, `taxCode` của công ty; `contactName` = họ tên nhân viên,
  `phone` / `email` = của nhân viên (null nếu chưa khai, không lấy của công ty) — form Tạo đơn điền sẵn người gửi theo đó.
- **Phạm vi đơn của nhân viên:** chỉ thấy vận đơn và đơn nháp **do mình tạo** (danh sách, chi tiết, hành trình, in, xuất Excel,
  thư viện mặt hàng). Người tạo vận đơn lưu ở cột có sẵn `dbo.MaVanDon.Customer_Staff_ID` (= `TCustomer_NguoiLienLac.ID`; 0 = tài khoản chính / hệ thống cũ),
  nháp cũng là dòng `dbo.MaVanDon` nên dùng chung cột này, sửa nháp không đổi người tạo; in từ nháp thì vận đơn thuộc người tạo nháp (admin in hộ vẫn là đơn của nhân viên).
  Tài khoản chính luôn thấy tất cả (đơn của mọi nhân viên và đơn cũ `Customer_Staff_ID` 0).
- **Quyền E-commerce:** `ecommerce.view` (xem đơn & cửa hàng), `ecommerce.orders` (nhập tay, nhập CSV, sửa, xác nhận / trả về, xóa, đồng bộ),
  `ecommerce.connect` (kết nối / ngắt cửa hàng).
  Tài khoản con chỉ thấy / xử lý đơn mình nhập tay hoặc nhập CSV (`dbo.DonTMDT.Nhan_Vien_Tao`);
  đơn tự đồng bộ từ sàn không có người tạo nên chỉ tài khoản chính thấy.
  Tên đăng nhập duy nhất toàn hệ thống (không trùng tài khoản con khác hay `Login_UserName` của khách nào).
  Khóa / đặt lại mật khẩu / xóa → refresh token cũ bị từ chối (nhân viên phải đăng nhập lại khi access token hết hạn).
  Tài khoản bị khóa đăng nhập trả 401 `ACCOUNT_DISABLED`.
- Frontend ẩn menu / chặn trang theo `SessionUser.permissions` (`features/auth/lib/permissions.ts`); backend vẫn kiểm tra `[HasPermission]`.

| Method | Path | Trạng thái | Mô tả |
|---|---|---|---|
| GET | `/account/staff` | Có sẵn | Quyền `account.staff`. `{ data: StaffAccount[] }` của khách đang đăng nhập |
| POST | `/account/staff` | Có sẵn | `{ userName, password, fullName, email?, phone?, phone2?, email2? }` → `{ data: StaffAccount, message }`. `userName` 3–50 ký tự `[A-Za-z0-9._@-]`; mật khẩu ≥ 8 ký tự có chữ và số. Trùng tên → 409 `USERNAME_TAKEN`; tối đa 100 tài khoản / khách |
| PUT | `/account/staff/:id` | Có sẵn | `{ fullName, email?, phone?, phone2?, email2?, active }` → `{ data: StaffAccount, message }` — `active: false` = khóa; gửi đủ hồ sơ (ô bỏ trống = xóa giá trị) |
| POST | `/account/staff/:id/reset-password` | Có sẵn | `{ newPassword }` → `{ message }` |
| DELETE | `/account/staff/:id` | Có sẵn | `{ message }` — đơn nhân viên đã tạo vẫn thuộc khách cha |

`StaffAccount`: `{ id, userName, fullName, email?, phone?, phone2?, email2?, active, createdAt }` (giờ Việt Nam, không offset). Cột bảng cũ: `fullName` = `Ten`, `phone` / `phone2` = `Di_Dong` / `Di_Dong2`, `email` / `email2` = `Email` / `Email2`; `Chuc_Vu`, `Phong_Ban` ghi 0, `Gioi_Tinh` để NULL (portal không dùng).
Tài khoản con gọi các endpoint trên → 403. Tài khoản con **không tự đổi mật khẩu**: `POST /auth/change-password` cần quyền `account.password` (chỉ tài khoản chính có) → tài khoản con nhận 403; admin đặt lại qua `POST /account/staff/:id/reset-password`. Frontend ẩn mục Đổi mật khẩu theo quyền này.

### 7.2 MyTracking cá nhân

Trang `/account/mytracking` (chỉ tài khoản chính, và chỉ khi CMS đã mở: `dbo.TCustomer.ViewLinkTracking = 1` — chưa mở thì phiên không có quyền `account.mytracking`, menu và trang bị ẩn, API trả 403 `MYTRACKING_NOT_ALLOWED`; CMS tắt có hiệu lực ngay với API, menu ẩn ở lần làm mới phiên; tài khoản con không bao giờ vào được; trang công khai của khách vẫn hiện) cấu hình trang tra cứu mang thương hiệu của khách: tiêu đề, mô tả,
tối đa 5 ảnh quảng cáo có link đích, tiêu đề ảnh (120 ký tự) và chữ nút (40 ký tự) tùy chọn,
cùng 1 hình nền. Lưu như trang mytracking.top cũ (30/10/2026): **thương hiệu + cổng liên lạc ở hồ sơ khách `dbo.TCustomer`**
(logo `Logo_ShippingMark` → `dbo.TCommonFile`, website `Bank`, màu `Column1` / `Column2`, cổng liên lạc `CongLienLac_*`;
địa chỉ `Address1` / điện thoại `Phone` chỉ đọc — thông tin người gửi trên bill); ưu đãi, ảnh nền, mạng xã hội ở `dbo.TCustomer_MyTracking` (1 dòng / khách),
ảnh quảng cáo ở `dbo.TCustomer_MyTracking_Banner` (1 dòng / ảnh, liên kết bằng `MyTrackingID`), dữ liệu API JSON ≤ 2 MB. Không có trạng thái
xuất bản (bảng cũ không có cột này): khách nào cũng có trang (thương hiệu từ hồ sơ khách) — ai có link `{VITE_MYTRACKING_URL}/tracking/{mã khách}/{số bill Việt An}?ref={mã REF}`
(vd `https://mytracking.top/tracking/SPVN/6174086?ref=`) cũng xem được và tra cứu vận đơn. Mã khách = `TCustomer.CustomerCode`
(cố định, không tự đặt). Chỉ tra đơn của khách đó (`POST /public/tracking/customers/{mã khách}`); không có số bill thì tra theo
mã REF (`CustomerBill`). Trên tên miền MyTracking, `/tracking/{mã khách}` (chưa có số bill) cũng mở trang của khách.
Link `/t/{slug}` và cột `Duong_Dan` đã bỏ (23/10/2026).

| Method | Path | Trạng thái | Mô tả |
|---|---|---|---|
| GET | `/account/mytracking` | Có sẵn | Quyền `account.mytracking`. `{ data: { config, customerCode, companyName } }` — `config` luôn có (chưa có dòng TCustomer_MyTracking thì phần ưu đãi / ảnh trống, thương hiệu lấy từ TCustomer); `customerCode` dựng link `/tracking/{mã khách}/...`; `companyName` = tên công ty theo `TCustomer.InvoiceCustomerName` (trống thì `CustomerName`; khách không sửa: backend ghi đè `config.brand.companyName` khi đọc, lưu và ở trang công khai) |
| PUT | `/account/mytracking` | Có sẵn | `{ config }` → như GET + `message`. Khóa transaction để hai tab không tạo trùng cấu hình; `config` phải là object, ≤ 2 MB; chuỗi không vượt độ dài cột (≤ 250 ký tự; website ≤ 150, cổng liên lạc ≤ 200, hotline ≤ 100). `brand.companyName` / `address` / `phone` gửi lên bị bỏ qua. Logo mới → 1 dòng `TCommonFile` + `TCustomer.Logo_ShippingMark` (cũng là shipping mark in trên bill); logo rỗng → `Logo_ShippingMark` NULL. Ảnh tải lên ≤ 200 KB được ghi thành tệp; SQL chỉ giữ `/Upload/...`. Sai → 400 `INVALID_MYTRACKING_CONFIG` |
| GET | `/public/mytracking/customers/:code` | **Mới** | Không cần đăng nhập. Trang của khách có mã `code` (không phân biệt hoa thường): `{ data: { config, customerCode } }`; không có khách → 404 (khách chưa cấu hình vẫn có trang, như trang cũ) |
| GET | `/public/mytracking/images/:folder/:name` | **Mới** | Không cần đăng nhập. Đọc tệp ảnh trong `Upload/Banner` hoặc `Upload/Logo_ShippingMark`; trả đúng MIME ảnh, cache một năm vì tên tệp theo mã băm; không có tệp → 404. Cấu hình trả link API cho ảnh hiện có trên đĩa, khi lưu lại chuyển về đường dẫn tương đối trong SQL. |

`config` theo `myTrackingSchema` (`features/mytracking/schema.ts`); backend ghi mọi trường vào cột có sẵn của bảng cũ và ảnh vào
bảng banner (thuộc tính lạ không được giữ), rồi dựng lại JSON cùng cấu trúc khi đọc; cổng liên lạc / mạng xã hội trả theo thứ tự ô
(`backend/docs/MYTRACKING_STORAGE.md`). Frontend kiểm tra lại bằng `parseConfig` khi đọc
(link chỉ nhận http/https, ảnh http/https hoặc data URL PNG/JPEG/WebP).
Preview trong trang cấu hình hiển thị vùng chờ kết quả tra cứu, không gọi API tracking. Có logo, thông tin thương hiệu và các
link mạng xã hội, chuyển Desktop / Mobile và cập nhật trực tiếp từ form. Ảnh JPG/JPEG/PNG/WebP
tối đa 200 KB được nén bằng canvas rồi gửi data URL; backend ghi ảnh thành tệp trong `Upload`, SQL chỉ lưu đường dẫn tối đa 250 ký tự.
Ảnh từ URL được kiểm tra tải/giải mã trước khi thêm (timeout 15 giây), giữ link gốc;
không tải về lưu hoặc nén. Giới hạn 200 KB sau nén áp dụng cho ảnh tải từ máy.
`ConfigRepository` tách lưu trữ khỏi component (`ApiConfigRepository` gọi server; test thay bằng bản giả). Không còn chế độ lưu localStorage (bỏ 28/10/2026).

Form chia khối theo mẫu HTML: thương hiệu, nội dung chính, quảng cáo, nền trang và liên hệ.
Ảnh có thể đổi thứ tự bằng kéo thả hoặc nút lên/xuống. Tiêu đề và chữ nút hiển thị bên dưới ảnh;
nút hiện khi có chữ trên nút, nhưng bị vô hiệu hóa nếu chưa có link website hợp lệ.
Ô “Link website của ảnh” lưu vào `images[].linkUrl`; ảnh và nút cùng mở link này trong tab mới.
Để trống chữ trên nút thì ẩn nút, ảnh vẫn mở link nếu có. Zalo/WhatsApp nhận URL http(s) hoặc số điện thoại,
chuyển thành link zalo.me/wa.me; số bắt đầu bằng 0 được hiểu là số Việt Nam (+84).
Liên hệ để trống thì không hiện nút trong preview. Cấu hình ảnh cũ không có tiêu đề/chữ nút vẫn đọc được.

### 7.3 Đăng nhập & hỗ trợ

| Method | Path | Trạng thái | Mô tả |
|---|---|---|---|
| POST | `/auth/change-password` | **Mới** | `{ currentPassword, newPassword }` — sai mật khẩu hiện tại trả 400 + `message`. Quy tắc: ≥ 8 ký tự, có chữ và số. Ghi vào `dbo.TCustomer.Login_Password` (dạng như hệ thống cũ); các thiết bị khác phải đăng nhập lại |
| POST | `/admin/login` | **Mới** | Trang quản trị /admin: `{ userName, password }` (tài khoản cố định trong code, chỉ lưu mã băm) → `{ data: { token, expiresAt, userName } }` — gửi lại bằng header `Authorization: Bearer`, không dùng cookie của khách |
| GET | `/admin/notifications` | **Mới** | 200 thông báo quản trị đăng mới nhất (không gồm thông báo riêng từ hỗ trợ) → `[AdminNotification]` = `{ id, title, status, important, pinned, publishAt: "yyyy-MM-ddTHH:mm", expiresOn: "yyyy-MM-dd" \| null, createdAt, createdBy, audience, customerTypes: number[], customerCodes: string[], recipients, readCustomers, readCount, emailStatus, emailRecipients, emailSent, emailError, items }`. `status` ∈ `draft \| scheduled \| live \| expired \| removed`; `audience` ∈ `all \| type \| pick`; `recipients` = số khách nhận có tài khoản portal; `readCustomers` / `readCount` = số khách / tài khoản đã đọc; `emailStatus` ∈ `none \| scheduled (chờ gửi khi đăng) \| sending \| sent \| partial \| failed \| no_recipients`. Quyền `admin.notifications` (chỉ va_admin) |
| POST | `/admin/notifications` | **Mới** | `{ title (≤ 200), items: [{ title?, body, images: string[], link?, detail? }], important, pinned, sendEmail, audience, customerTypes, customerCodes, publishAt?, expiresOn?, publish }` → `{ data: AdminNotification, message }`. 1–10 tin, bỏ tin trống; mỗi tin `body` ≤ 4000 ký tự chữ (HTML ≤ 30000, được lọc theo danh sách thẻ / kiểu chữ cho phép), `detail` ≤ 20000 ký tự chữ (HTML ≤ 150000; có `detail` thì không được có `link`), ≤ 5 ảnh (tên tệp đã tải lên — không còn trên máy chủ → 400 `NOTIFICATION_IMAGE`), `link` http/https ≤ 500; có từ 2 tin thì mỗi tin cần `title` (lỗi tin → 400 `NOTIFICATION_ITEM` "Tin n: …"). `audience: type` cần `customerTypes` (`TCustomer.CustomerTypeID`; trống → 400 `NOTIFICATION_TYPES`), `pick` cần `customerCodes` (≤ 500 mã khách, không tồn tại → 400 `NOTIFICATION_UNKNOWN_CUSTOMERS`). `publish: false` = lưu nháp; `true` = đăng, `publishAt` ở tương lai → hẹn giờ (khách thấy từ giờ đó, email gửi khi tới giờ — kiểm tra mỗi phút). `expiresOn` = hiện tới hết ngày đó (trước giờ đăng → 400 `NOTIFICATION_EXPIRES`). Lưu 1 dòng `dbo.TThongBao`: cài đặt + `Noi_Dung` bản chữ tóm tắt + cột JSON `Tin` (từng tin) + `Khach_Nhan` (khách chỉ định ",id,"). Email: mỗi tin 1 khối kèm ảnh và link riêng, BCC lô 50 tới email hồ sơ của khách nhận có tài khoản portal + email tài khoản con đang hoạt động của các khách đó, tối đa 450 địa chỉ / lần; chưa cấu hình email → 400 `EMAIL_NOT_CONFIGURED` |
| GET | `/admin/troubles` | **Mới** | 300 yêu cầu (hỗ trợ & sự cố / góp ý / lời nhắn trang chủ, bảng `dbo.TContact`) cập nhật gần nhất của mọi khách → `[{ ticket: SupportTicket, customerCode, companyName, isStaff, managerId?, managerName?, email? }]` (`managerId` / `managerName` = nhân viên phụ trách khách `TCustomer.Staff_ID` → `USERS`, không có khi chưa phân công). `?staffId=` (USERS.ID) chỉ lấy khách của nhân viên đó — /admin xem tất cả; CMS dùng cho nhân viên thường (`USERS.IS_ADMIN` / `VIEW_CUSTOMER_ALL` = 1 mới xem hết). Quyền `admin.troubles` (chỉ va_admin) |
| POST | `/admin/troubles/:id/reply` | **Mới** | `{ reply?, status? }` (ít nhất 1; `status` ∈ `new \| doing \| waitc \| done`; `reply` ≤ 4000) → `{ data, message }`. `reply` nối vào `TContact.Content` (đoạn `--- CS Việt An · …`), `status` đổi `TContact.Status`; **không** gửi thông báo — khách xem ở /troubles. `waitc` = khách trả lời lại được (`POST /troubles/:id/reply`). Lời nhắn trang chủ (khách vãng lai) không nhận `reply` → 400 `TROUBLE_CONTACT_NOTE` |
| DELETE | `/admin/notifications/:id` | **Mới** | Xóa hẳn thông báo, các tin, khách nhận và lượt đã đọc → `{ message }` (email đã gửi không thu hồi; tệp ảnh giữ lại) |
| PUT | `/admin/notifications/:id` | **Mới** | Như POST — sửa nháp hoặc thông báo đã đăng (thay toàn bộ tin / khách nhận, giữ lượt đã đọc; đang hiện thì giữ giờ đăng; email đã gửi không gửi lại). Thông báo đã gỡ gửi `publish: true` = đăng lại |
| POST | `/admin/notifications/:id/remove` | **Mới** | Gỡ khỏi portal của khách (`Trang_Thai` 2; email đang chờ bị hủy) → `{ data: AdminNotification, message }` |
| GET | `/admin/notifications/audience` | **Mới** | `{ data: { total, types: [{ id, name, count }] } }` — số khách có tài khoản portal, chia theo `TCustomer.CustomerTypeID` — liệt kê mọi loại trong `dbo.TCustomerType` (kể cả 0 khách), tên lấy `CustomerTypeName`; mã loại khách dùng mà danh mục không có → "Loại {id}" |
| GET | `/admin/notifications/:id/readers` | **Mới** | `{ data: [{ customerCode, companyName, accounts, readAt }] }` — 500 khách đọc gần nhất |
| POST | `/admin/notifications/images` | **Mới** | `multipart/form-data` trường `file`: JPG / PNG / WebP ≤ 2 MB (kiểm tra chữ ký tệp; frontend thu nhỏ ảnh rộng > 1600px) → `{ data: { name } }`. Ghi `Upload/ThongBao/{sha256}.{ext}` (thư mục `Notifications:UploadDirectory`, mặc định cùng thư mục Upload với MyTracking); sai → 400 `NOTIFICATION_IMAGE_INVALID` |
| POST | `/admin/notifications/test-email` | **Mới** | `{ to, title, items, important }` (`items` như POST `/admin/notifications`) — gửi thử email của nội dung đang soạn tới `to` (≤ 5 địa chỉ, cách nhau dấu phẩy / chấm phẩy), tiêu đề thêm "[Gửi thử]"; không lưu DB, không gửi khách → `{ data: số địa chỉ đã gửi, message }`. 400 `NOTIFICATION_TEST_EMAIL` (email sai / quá 5), `EMAIL_NOT_CONFIGURED`, lỗi nội dung như POST; 422 `NOTIFICATION_TEST_EMAIL_FAILED` (SMTP lỗi) |
| POST | `/auth/login` | **Mới** | `{ username, password, remember }` — `username` là tên đăng nhập của khách (`dbo.TCustomer.Login_UserName`), mật khẩu so với `Login_Password`; không khớp thì thử tài khoản con của nhân viên (§7.1). Đúng: đặt cookie phiên (httpOnly; `remember: false` → cookie hết khi đóng trình duyệt) và trả `{ data: SessionUser }`. Sai: 401 + `message` Sai mật khẩu 5 lần trong 15 phút cùng tên đăng nhập → 401 `LOGIN_LOCKED` 5 phút, tái phạm gấp đôi 10 / 20 / 40 phút… tối đa 24 giờ (19/11/2026; kể cả mật khẩu đúng; giữ trong bộ nhớ, không bảng DB; `/admin/login` cũng vậy) |
| POST | `/auth/verify-otp` | **Mới** (04/11/2026) | OTP khách — chỉ khi bật cấu hình `CustomerOtp:Mode = "on"` (mặc định `"off"`: `/auth/login` như cũ). Bật: `/auth/login` đúng mật khẩu → **không cấp phiên**, trả `{ data: { otpRequired: true, challengeId, email (đã che), expiresInSeconds, needEmail, suggestedEmail } }`. **Lần đầu** (tài khoản chưa xác nhận email — sổ `App_Data/otp-email-confirmed.json` của backend, kể cả khách đã có email hồ sơ; hoặc email hồ sơ đã bị đổi): `needEmail: true`, chưa gửi mã — gọi `POST /auth/otp-email` `{ challengeId, email, acceptTerms: true, termsVersion }` (đồng ý xử lý dữ liệu cá nhân theo Luật BVDLCN 2025, ĐKDV mục 15; thiếu → 422 `CONSENT_REQUIRED`; email sai / `@vietanexpress.com` → 422 `OTP_EMAIL_INVALID`) → gửi mã tới email đó, trả thử thách mới. Nhập đúng mã → email **ghi đè** `TCustomer.Email` (tài khoản chính) / `TCustomer_NguoiLienLac.Email` (tài khoản con) + ghi sổ đã xác nhận (kèm lúc và phiên bản đồng ý). **Lần sau**: mã gửi thẳng tới email đã xác nhận. Máy chủ mail lỗi ở bước mật khẩu → cấp phiên như cũ (ghi log). Bước 2: `{ challengeId, code }` (`?useCookies=false` như `/auth/login`) → phiên + `{ data: SessionUser }`. Sai → 401 `OTP_INVALID`; hết hạn / đã dùng / sai 5 lần → 401 `OTP_EXPIRED`. Mã 5 phút, ở bộ nhớ backend; gửi lại = gọi lại `/auth/login`. Mỗi lần đăng nhập bằng mật khẩu đều hỏi mã; phiên giữ tối đa 14 ngày (`Jwt:MaxSessionDays`) như cũ |
| GET | `/auth/session` | **Mới** | Phiên hiện tại cho web portal, **luôn 200**: đã đăng nhập → `{ data: SessionUser }`; access token hết hạn mà còn refresh cookie → làm mới (đặt lại cookie) rồi trả người dùng; chưa đăng nhập → `{ data: null }`. Frontend dùng thay `/me` để mở trang khi chưa đăng nhập không sinh lỗi 401 |
| POST | `/auth/refresh` | Có sẵn | Đổi refresh token (cookie) lấy phiên mới — frontend tự gọi 1 lần khi gặp 401; bị **429** (giới hạn 300 / phút / IP) thì đợi theo header `Retry-After` rồi thử lại, tối đa 3 lần (12/11/2026). Đăng nhập (`/auth/login`, `/auth/vietan/login`, `/admin/login`) 60 / phút / IP; `otp-email` / `verify-otp` quota riêng 60 / phút / IP |
| POST | `/auth/logout` | **Mới** | Thu hồi refresh token (cookie, hoặc body `{ refreshToken }` khi không dùng cookie) và access token gửi kèm — token cũ dùng lại → 401 — rồi xóa cookie. Không dùng bảng DB: danh sách token thu hồi giữ trong bộ nhớ + file `App_Data/revoked-tokens.json` của backend tới khi token hết hạn. Access token 5 phút (`Jwt:AccessTokenMinutes`); refresh `Jwt:RefreshTokenDays` / `SessionRefreshTokenHours`, tự gia hạn khi mở trang nhưng không quá `Jwt:MaxSessionDays` (14) ngày từ lần nhập mật khẩu; đổi mật khẩu để huỷ phiên trên mọi thiết bị. `POST /admin/logout` (header Authorization) thu hồi token quản trị (`Jwt:AdminTokenMinutes`, 15 phút). Mọi response `/api` mặc định `Cache-Control: no-store` |
| GET | `/me` | **Mới** | `{ data: SessionUser }` (`customerCode, companyName, contactName, email, phone, address, taxCode` từ `dbo.TCustomer` — form Tạo đơn điền sẵn các ô người gửi còn trống, khách vẫn sửa được) — chưa đăng nhập / hết phiên trả **401**. Trang ngoài (`/`, `/login`) và lớp chặn portal dựa vào endpoint này |

`SessionUser`: `{ customerCode, companyName, contactName?, email?, phone?, address?, taxCode?, avatarUrl?, defaultBranch?, userName, fullName, accountType: "customer"|"staff"|"vietan", isAdmin, roles, permissions, agentUserName?, agentName? }` — tài khoản con: `userName` / `fullName` của nhân viên, hồ sơ công ty của khách cha. `vietan` = nhân viên Việt An làm thay khách (§7.4): `agentUserName` / `agentName` của nhân viên, phần còn lại của khách đang chọn (`customerCode` trống = chưa chọn khách).

### 7.4 Nhân viên Việt An tạo đơn giúp khách (từ 02/11/2026)

Nhân viên Việt An (`dbo.USERS`, đăng nhập bằng `USER_NAME` / `USER_PASSWORD` như CMS — chữ thường, rồi nhập mã OTP gửi email `EMAIL1` — từ 02/11/2026) đăng nhập portal, chọn khách rồi dùng **chính các trang của khách**; mật khẩu của khách không cần và không đổi. Phạm vi khách theo vai trò `dbo.ACL_ROLES_USERS` → `ACL_ROLES` (06/11/2026): `Administrator` hoặc `CS` + `ALL` = mọi khách (không dùng `IS_ADMIN` / `VIEW_CUSTOMER_ALL`); CS không có `ALL` = `TCustomer.Staff_ID` là mình hoặc ID mình trong `TCustomer.SubTer`; sale / vai trò khác = `Staff_ID`; `managerName` chỉ trả cho Administrator / CS, còn lại khách có `TCustomer.Staff_ID` = `USERS.ID`. Khi đã chọn khách, phiên có mọi quyền của tài khoản chính trừ nhóm Tài khoản (`account.mytracking`, `account.staff`, `account.password`), thêm `vietan.act` (chọn khách) và `vietan.troubles` (quản lý hỗ trợ). Token có claim `va_user` (USERS.ID); chưa chọn khách thì không có `customer_id`. Làm mới phiên kiểm tra nhân viên còn `ACTIVE` và chưa đổi mật khẩu; khách không còn trong phạm vi → phiên về "chưa chọn khách". Xem thông báo của khách không đánh dấu đã đọc thay khách.

| Method | Path | Ghi chú |
|---|---|---|
| POST | `/auth/vietan/login` | Bước 1: `{ userName, password, remember }` → đúng mật khẩu thì **chưa cấp phiên**: gửi mã OTP 6 số tới email `USERS.EMAIL1` (hiệu lực 5 phút, dùng 1 lần; gọi lại = gửi mã mới, mã cũ mất hiệu lực) → `{ data: { challengeId, email (đã che, vd "th***@gmail.com"), expiresInSeconds } }`. Sai → 401 `INVALID_CREDENTIALS`; sai 5 lần (mật khẩu + OTP cộng chung) → `LOGIN_LOCKED` (khóa riêng tiền tố `vietan:`). **Chưa có email** (`USERS.EMAIL1` trống / không phải email, 16/11/2026) → chưa gửi mã: `{ data: { challengeId, email: "", expiresInSeconds, needEmail: true } }`, nhân viên tự nhập email ở `/auth/vietan/otp-email`; tài khoản dùng chung `vietan.hue` bỏ OTP; máy chủ chưa cấu hình SMTP → 422 `OTP_EMAIL_NOT_CONFIGURED`; gửi lỗi → 422 `OTP_EMAIL_FAILED`. Dev (Development) thiếu email / SMTP → mã ghi ra log backend. Mã giữ trong bộ nhớ backend (không bảng DB). **Hôm nay đã nhập OTP trên trình duyệt này** (cookie HttpOnly `va_otp_day`, đặt khi `verify-otp` thành công, hết hạn 24h giờ Việt Nam, đăng xuất không xóa, đổi mật khẩu thì mất hiệu lực): đúng mật khẩu là cấp phiên luôn → cookie phiên + `{ data: SessionUser }` (không có `challengeId`), vẫn tính 1 phiên / nhân viên |
| POST | `/auth/vietan/otp-email` | Tài khoản chưa có email (`needEmail`): `{ challengeId, email }` (đúng 1 địa chỉ, ≤ 150 ký tự) → gửi mã tới email đó, trả thử thách mới `{ challengeId, email (đã che), expiresInSeconds }`. Email chỉ ghi vào `USERS.EMAIL1` khi `verify-otp` đúng mã, và chỉ khi cột vẫn trống. Sai dạng → 400 `OTP_EMAIL_INVALID`; tài khoản đã có email → 422 `VIETAN_EMAIL_ALREADY_SET`; thử thách hết hạn → 401 `OTP_EXPIRED` |
| POST | `/auth/vietan/verify-otp` | Bước 2: `{ challengeId, code }` → cookie phiên (như `/auth/login`) + `{ data: SessionUser }`. **1 phiên / nhân viên**: xác nhận OTP thành công thì mọi phiên trước của nhân viên đó hết hiệu lực — `/auth/refresh`, `/auth/session`, `/auth/vietan/act-as` của máy cũ trả 401 `SESSION_EXPIRED` (máy cũ bị đăng xuất khi access token 5 phút hết hạn / mở lại trang) (`accountType: "vietan"`, chưa gắn khách, quyền `vietan.*`). Sai mã → 401 `OTP_INVALID`; hết hạn / đã dùng / sai 5 lần với 1 mã → 401 `OTP_EXPIRED` (đăng nhập lại để nhận mã mới) |
| GET | `/auth/vietan/customers?q=&all=true` | Khách trong phạm vi, tìm theo mã / tên / SĐT, tối đa 50 → `{ data: [{ id, code, companyName, phone?, address?, loginUserName?, isNew, managerId?, managerName?, outOfScope }] }`. `all=true` + `q` (gợi ý tên công ty khi làm khách mới, 20/11/2026): tìm trên mọi khách; khách ngoài phạm vi sale có `outOfScope: true` + `managerName` (người phụ trách), không làm thay được (`isNew` = khách mới tạo trên portal, chưa có mã khách — `TCustomer.CustomerCode` trống (26/11/2026, trước theo `CustomerSource` = "Portal - Khách mới"); `managerId` / `managerName` = nhân viên phụ trách `Staff_ID`, null khi khách mới chưa được gán — `Staff_ID` còn bằng `Reg_ID` người tạo). Thứ tự: khách mới trước, rồi khách có đơn (cả nháp) trong 90 ngày — ngày tạo đơn gần nhất trước, cùng ngày thì nhiều đơn hơn trước — rồi theo mã khách. Có `q` thì xếp trong 200 kết quả khớp đầu. Quyền `vietan.act` |
| GET | `/auth/vietan/customers/duplicate?phone=` | Khách mới (20/11/2026): số điện thoại người gửi đã có ở khách nào → `{ data: { id, code, companyName, phone?, address?, loginUserName?, isNew, managerName?, outOfScope } | null }` — 9 số cuối của từng số trong ContactPhone / Tel / Phone, mọi khách; cùng kiểm tra lưu nháp / in bill làm (422 `CUSTOMER_EXISTS`). Không xét tên |
| POST | `/auth/vietan/customers/new` | Tạo khách mới (khách lần đầu gửi): dòng `dbo.TCustomer` tạm — không ghi `CustomerSource`, `Staff_ID` = `Reg_ID` = nhân viên đang làm, `CustomerCode` NULL (CS đặt ở CMS; có mã thì hết là khách mới). Từ 08/12/2026 nút "Tạo khách mới" gọi `?deferred=true`: **chưa thêm dòng** — phiên khách mới chưa lưu (`pendingNewCustomer: true`, `customerId` trống); lần lưu nháp / import nháp / in / gán NV kinh doanh đầu tiên frontend gọi lại không `deferred` (kèm `?phone=` SĐT người gửi nếu có — trùng khách đã có thì 422 `CUSTOMER_EXISTS`, không tạo dòng) mới thêm dòng; không còn dùng lại dòng trống → cookie phiên gắn khách đó + `{ data: SessionUser }` (`newCustomer: true`; `managerPending` = chưa gán người phụ trách (sale tự tạo = đã gán cho sale đó); `salesPending` = chưa gán và người tạo không phải sale — phải gán NV kinh doanh trước khi in bill; `canAssignManager` = nhân viên là quản trị / CS). In bill (`/drafts/{id}/print`) của khách mới ghi tên, số điện thoại, địa chỉ, email, MST / CCCD người gửi vào hồ sơ (`CustomerName`, `Phone`, `Address1`, `Email`, `TaxCode`; ô trống giữ giá trị cũ; 03/12/2026) cho tới khi CS đặt mã khách ở CMS — cột khác nhân viên điền ở CMS. **1 khách mới = 1 người gửi** (09/12/2026): lưu nháp (`POST/PUT /drafts`) / import nháp có SĐT người gửi khác người đang giữ khách mới (hồ sơ đã ghi, chưa có thì nháp đã lưu sớm nhất; trùng cả tên lẫn địa chỉ = khách đổi số thì được) → 422 `NEW_CUSTOMER_OTHER_SENDER` (import: lỗi ở dòng); in bill mà vẫn tách khách (nháp cũ lẫn người gửi) thì nháp chưa in cùng người gửi chuyển theo khách mới. Quyền `vietan.act` |
| — | Tạm dừng | Sale (không kiêm quản trị / CS) bị tạm dừng tạo khách mới tới giờ `SessionUser.newCustomerPausedUntil` (`NewCustomerRules.SalePausedUntil`) → `POST /auth/vietan/customers/new` 403, in bill cần tách khách mới 422 `NEW_CUSTOMER_PAUSED` |
| GET | `/auth/vietan/support-staff` | Chính nhân viên đang gọi (dòng đầu) + nhân viên còn hoạt động có vai trò `Sale` / `CS` (`dbo.ACL_ROLES`) → `{ data: [{ id, userName, fullName }] }`. Chỉ `SessionUser.canAssignManager` (vai trò Administrator / CS), còn lại 403 `VIETAN_CANNOT_ASSIGN` |
| PUT | `/auth/vietan/customers/{id}/manager` | `{ staffId }` → gán nhân viên phụ trách (`TCustomer.Staff_ID`) cho khách mới. Chỉ quản trị / CS (403 `VIETAN_CANNOT_ASSIGN`); khách không còn là khách mới / nhân viên không thuộc sales, CS → 422 `VIETAN_ASSIGN_FAILED` |
| GET | `/auth/vietan/customer-types` | Loại khách của CMS (`TBaseCode` nhóm `LoaiKhachHang`) → `{ data: [{ id, name }] }`; `id` = `TCustomer.CustomerTypeID` (CN = 0) |
| PUT | `/auth/vietan/customers/{id}/type` | `{ typeId }` → gán loại khách cho khách mới trong phạm vi (sale, CS, quản trị). **Mỗi khách 1 lần** — đã có loại / không còn là khách mới / loại không có trong danh mục → 422 `VIETAN_ASSIGN_TYPE_FAILED`; sửa thì CS làm trong CMS. `SessionUser.customerTypeId` và dòng khách trả loại đã gán (null = chưa) |
| POST | `/auth/vietan/act-as` | `{ customerId }` → cookie phiên mới gắn khách (giữ "ghi nhớ" và mốc nhập mật khẩu) + `{ data: SessionUser }`. `customerId: 0` → bỏ khách đang làm, về phiên chưa gắn khách (nút "Về trang quản trị" — chỉ còn quyền `vietan.*`, không tạo đơn / book bill). Khách ngoài phạm vi → 403 `CUSTOMER_OUT_OF_SCOPE`; tài khoản khách gọi → 403 `VIETAN_STAFF_ONLY` |
| GET | `/troubles/manage` | Như `GET /admin/troubles` nhưng chỉ khách trong phạm vi — trang Hỗ trợ & góp ý của nhân viên là trang quản lý. Quyền `vietan.troubles` |
| POST | `/troubles/manage/:id/reply` | Như `POST /admin/troubles/:id/reply`, yêu cầu ngoài phạm vi → 404. Quyền `vietan.troubles` |
| GET | `/vietan/orders` | **Mới (05/11/2026)** — trang "Đơn các khách hàng" (`/orders/managed`): như `GET /orders` (cùng tham số lọc / sắp xếp / phân trang, cùng dạng trả về); thêm trường tìm `kh:` (Tên khách hàng) — khớp mã / tên công ty / tên hóa đơn / người liên hệ / SĐT / tên đăng nhập của khách (TCustomer, tối đa 200 khách / từ khóa) hoặc tên khách ghi trên đơn (`MaVanDon.CustomerName`) nhưng đơn của mọi khách trong phạm vi (`TCustomer.Staff_ID` = `USERS.ID`; vai trò `Administrator` = mọi khách), không phụ thuộc khách đang chọn; mỗi dòng thêm `customer: { id, code, name, createdBy?, senderName? }` (tên công ty TCustomer, khách không còn hồ sơ → `MaVanDon.CustomerName`; `senderName` = tên người gửi trên vận đơn `MaVanDon.SenderName`, cột "Người gửi" đầu bảng — 06/11/2026). Quyền `vietan.orders` (có cả khi chưa chọn khách) Mỗi dòng `customer.createdBy` (05/11/2026) = tên đăng nhập tài khoản tạo đơn, chỉ có ở đây (khách không thấy): `MaVanDon.CreateUser` > 0 → `USERS.USER_NAME`, `Customer_Staff_ID` > 0 → `TCustomer_NguoiLienLac.TinhCach`, còn lại `TCustomer.Login_UserName`; không tra được → null. Phạm vi "mọi khách" gồm cả nhân viên có vai trò Administrator ở `dbo.ACL_ROLES_USERS` → `ACL_ROLES.NAME` (chỉ đọc; máy chưa có 2 bảng thì bỏ qua). |
| GET | `/vietan/orders/:bill` · `/vietan/orders/:bill/events` | Như `/orders/:bill` (kèm `customer`) và `/orders/:bill/events`, trong phạm vi trên; ngoài phạm vi → 404. Quyền `vietan.orders` |
| GET | `/vietan/orders/print` · `/vietan/orders/export` | Như `/orders/print` (không có `duty`) và `/orders/export`, trong phạm vi trên (bảng kê không ghi tên 1 khách ở đầu). Quyền `vietan.orders` |
| GET | `/vietan/orders/:bill/copy` | Như `/orders/:bill/copy` trong phạm vi trên (19/11/2026) — nút "Copy đơn" ở trang Tất cả đơn hàng hỏi **tiếp tục khách của đơn** (`act-as` khách đó) hay **tạo khách mới** (`customers/new`, form mở với người gửi trống), rồi mở `/orders/new?from=:bill&all=1[&newSender=1]`. Quyền `vietan.orders` |
| GET | `/orders/deleted` · `/vietan/orders/deleted` | **Mới (12/11/2026)** — mục "Đơn đã xóa" (`MaVanDon.Status = 2`): như `GET /orders` / `GET /vietan/orders` (lọc `q`, `searchField`, `type`, `fromDate`, `toDate`, phân trang, sắp xếp; bỏ `status`, cân), mỗi dòng thêm `deleted: { at, by?, reason? }` (`at` 'dd/MM/yyyy HH:mm', chỉ ngày nếu mất nhật ký; `by` tên đăng nhập nhân viên xóa). Quyền `shipments.view` / `vietan.orders` |
| GET | `/orders/deleted/:bill` · `/vietan/orders/deleted/:bill` | Chi tiết 1 đơn đã xóa như `/orders/:bill`, kèm `deleted`. Đơn đã xóa không có ở `/orders/:bill`, tracking, bảng kê, in; `/orders/:bill/copy` vẫn đọc được (copy tạo đơn mới) |
| POST | `/vietan/pod/read` | **Mới (09/12/2026)** — POD (biên bản giao hàng) CS tải lên: multipart `file` (PDF ≤ 10 MB) → `{ data: { bill?, delivered, deliveredAt?, receiver?, location? } }` đọc sẵn từ chữ PDF (mẫu Detrack — 3PEX SG; `deliveredAt` "yyyy-MM-ddTHH:mm" giờ địa phương trên POD), chưa lưu. Quyền `vietan.pod` — phiên nhân viên Việt An vai trò CS / Administrator mới có (`canAssignManager`); trang portal `/pod` "Cập nhật POD" (`POD_CS_ONLY` 403) |
| GET · PUT · DELETE | `/vietan/pod/:bill` | GET → `{ data: { bill, deliveredAt, receiver, location?, uploadedBy?, uploadedAt } \| null }`; PUT multipart `file?` (bắt buộc lần đầu), `deliveredAt`, `receiver`, `location?` — bill phải có trong `dbo.Orders` (`POD_BILL_NOT_FOUND`); DELETE gỡ POD. Lưu ở `App_Data/pod` (không bảng mới, không ghi `Order_Tracking`); hành trình (`/public/tracking`, `/orders/:bill/events`) thêm sự kiện "Delivered – received by …" và coi là đã giao; lưu / xóa còn ghi / xóa cột POD của CMS `dbo.Orders.BOD` ("dd/MM/yyyy HH:mm, Delivered - Signed for by : tên"; xóa chỉ khi BOD vẫn đúng giá trị portal ghi) và thêm / gỡ dòng POD trong `dbo.Order_TrackingDetail.Detail` (HTML hành trình CS gõ ở CMS, cùng mẫu bảng ngày | giờ · nội dung · nơi; giữ phần CS đã gõ) — PUT trả thêm `cmsUpdated` (false = chưa ghi được). `GET /vietan/pod/:bill/file` → PDF (chỉ CS / quản trị; khách không xem được file) |
| POST | `/orders/:bill/delete` · `/vietan/orders/:bill/delete` | **Chỉ nhân viên Việt An** (quyền `vietan.orders`, khách → 403): body `{ reason }` bắt buộc ≤ 500 ký tự (400 `ORDER_DELETE_REASON_REQUIRED` / `_TOO_LONG`). Chỉ đơn chưa đi: có ngày gửi / POD → 422 `ORDER_ALREADY_SENT`; kho đã nhận (`dbo.Orders`) → 422 `ORDER_IN_WAREHOUSE`. Thành công → `Status = 2`, `ModifyUser` / `ModifyDate` = người / ngày xóa, lý do ở `App_Data/deleted-orders.json`. `/orders/…` = khách đang làm thay, `/vietan/…` = mọi khách phụ trách |
| POST | `/orders/deleted/:bill/restore` · `/vietan/orders/deleted/:bill/restore` | Chỉ nhân viên Việt An: khôi phục → `Status = 1`, giữ số bill, bỏ lý do khỏi nhật ký |

Đơn nhân viên tạo / sửa / in: `MaVanDon.CreateUser` / `ModifyUser` = `USERS.ID` (cột có sẵn; khách tự làm = 0 như hệ thống cũ, `Customer_Staff_ID` = 0). `GET /drafts`, `GET /orders` trả thêm `createdByVietAn: true` khi `CreateUser > 0` — khách thấy nhãn "Việt An tạo giúp". Trang "Đơn các khách hàng" chỉ xem / in / xuất: không copy đơn, không báo sự cố — tạo đơn (book bill) vẫn chọn khách ở `/chon-khach` rồi dùng trang của khách như cũ.

Người gửi trong payload đơn (`shipper`) có thêm `originalShipper` — tên shipper gốc khi khách là đơn vị forwarder gửi hộ, ghi vào `dbo.MaVanDon.Ten_Khach_Cua_FWD` khi in & cấp bill (tối đa 150 ký tự, không bắt buộc).

Khi `/me` trả 404/501 (backend chưa bật đăng nhập), frontend cho vào portal ở chế độ thử. Khi bật đăng nhập, mọi endpoint của portal nên trả 401 nếu không có phiên hợp lệ.

**Khớp với backend .NET (JWT):** backend phát JWT (`ICurrentUser` đọc claim `sub`, `customer_id`, `permission`…). Frontend **không** lưu token trong JavaScript — hãy đặt JWT vào cookie `httpOnly; Secure; SameSite=Lax; Path=/api` khi `POST /auth/login`, và cấu hình `JwtBearer` đọc token từ cookie trong `Events.OnMessageReceived` (vẫn nhận header `Authorization: Bearer` cho API Tracking / tích hợp ngoài). `remember: true` → cookie có `Expires` (VD 30 ngày); `false` → cookie phiên. `POST /auth/logout` xóa cookie. Nếu dùng refresh token thì cũng để trong cookie httpOnly riêng.

---

## 8. Trang ngoài (công khai, không cần đăng nhập) — `features/landing`

| Method | Path | Trạng thái | Mô tả |
|---|---|---|---|
| POST | `/public/tracking/customers/:code` | **Mới** | Như `POST /public/tracking` nhưng chỉ tìm trong đơn của khách có mã `code` (trang MyTracking). Mã khách không tồn tại / bill của khách khác → `found: false` |
| POST | `/public/tracking` | **Mới** | Tra cứu vận đơn trên trang chủ. Body `{ "bills": string[] }` (1–10 mã, đã viết hoa, bỏ trùng). Trả `{ data: TrackResult[] }` đúng thứ tự `bills` |
| POST | `/public/contact` | **Có sẵn** | Form "Gửi lời nhắn" (không cần đăng nhập, 3 lần / phút / IP). Body `{ name, phone, email, message }` (`email` có thể rỗng; tên ≤ 100, SĐT 9–15 ký tự, nội dung 10–2000) → `{ message }` hiện lên toast. Ghi `dbo.TContact` như form liên hệ trang chủ website cũ (`KeyWord` "ContactHome", `Title` trống, `FormType` "Portal - Liên hệ", `CustID` 0, `Name` / `Phone` / `Email` / `Content`), gửi email về hộp thư Việt An (Reply-To = email khách); hiện ở tab Hỗ trợ & sự cố của /admin (`kind` `lien_he`, chỉ đổi trạng thái — không gửi ghi chú được, 400 `TROUBLE_CONTACT_NOTE`) |

`TrackResult` (xem `features/landing/types.ts`):

```json
{ "bill": "6156979", "found": true, "status": "fly", "service": "Chuyển phát nhanh", "destination": "Úc",
  "events": [{ "time": "29/09/2026 14:20", "title": "Đã bay", "location": "SGN" }] }
{ "bill": "VA999999", "found": false }
```

- `status` dùng chung mã với đơn hàng: `wait | fly | ok` (nhãn 1 đơn: có POD → ok, có ngày gửi → fly, còn lại → wait). `events` mới nhất trước.
- Tìm theo **mã bill Việt An hoặc mã hãng** (tracking DHL/FedEx/UPS/TNT). Chỉ trả thông tin hành trình — **không** trả tên/địa chỉ/điện thoại người gửi, người nhận, giá cước.
- Hai endpoint này mở công khai nên cần **giới hạn tần suất** theo IP (VD 30 lần/phút cho tracking, 5 lần/giờ cho contact) → trả **429** + `message` tiếng Việt. Validate lại phía server (tên ≤ 100, nội dung 10–2000 ký tự, số điện thoại 9–15 ký tự số).
- `/public/contact` lưu lại để nhân viên kinh doanh xử lý (và/hoặc gửi email thông báo nội bộ).

---

## 9. Open API cho khách kết nối tạo bill (17/12/2026 — backend đủ API v1; trang dev cho khách §9.1)

Tài liệu gửi khách: [`OPEN_API.md`](OPEN_API.md) (nguồn chuẩn cho endpoint, trường, mã lỗi). Mục này chỉ ghi phần nội bộ: quyết định, lưu trữ, ánh xạ cột.

**Quyết định (người dùng chốt 17/12/2026):** CS / quản trị bật API cho từng khách và tạo khóa gửi khách (khách không tự tạo); đơn cấp bill luôn, công tắc theo khách (tắt = lưu `Status 0` chờ CS in); luôn bắt buộc invoice với PACK (không có "Việt An khai hộ"); sandbox = khóa thử trong cùng database (bảng `ApiSandboxShipment`), cùng URL; nhãn = link HTML có hạn; hủy: chưa cấp bill xóa luôn, đã cấp bill tạo yêu cầu hỗ trợ; chống trùng theo `reference` = `MaVanDon.CustomerBill`; 120 request / phút / khóa, batch ≤ 100; IP cho phép không bắt buộc, khách tự khai ở portal; ĐKDV = thỏa thuận ký riêng; webhook + báo giá để v2. Xác thực kiểu J&T (`apiAccount` + chữ ký): HMAC-SHA256 trên `timestamp\nnonce\nMETHOD\nPATH\nBODY`.

**Database riêng `vietan_openapi`** (17/12/2026 người dùng chọn database mới thay bảng `TCustomer_ApiKey` trong `vietanexpress`; `vietanexpress` không thêm bảng / cột): khách được bật, khóa, IP, đơn tạo qua API → bill, nhật ký request — thiết kế + script ở `backend/docs/OPEN_API_DATABASE.md`. Vận đơn vẫn ghi `MaVanDon`. Đánh dấu đơn nguồn API = dòng `ApiShipment` (không cần cột ở MaVanDon).

**Ánh xạ trường → cột** (dùng chung bộ dựng đơn với `POST /drafts` + `/drafts/:id/print`, không viết luồng ghi riêng):

| Open API | Cột |
|---|---|
| `reference` | `MaVanDon.CustomerBill` (≤ 50; trùng trong khách, bỏ Status 2 → trả đơn cũ) |
| `service.carrier` + `hub` | `Dich_Vu` = `"carrier\|hub"` đúng chữ danh mục `TGroupBaseCode` / `TBaseCode` |
| `description` | `Ten_hang` |
| `shipper.*` (trống = hồ sơ TCustomer) | `SenderName`, `SenderContactName`, `SenderPhone`, `SenderEmail`, `SenderAddress`, `SenderTax`; `originalShipper` → `Ten_Khach_Cua_FWD` |
| `receiver.*` | `ConsigneeName`, `ConsigneeContactName`, `ConsigneePhone` / `ConsigneePhoneCode`, `ConsigneeEmail`, `CONSIGNEE_VAT_Tax`, `ConsigneeIossNo`, `ConsigneeEoriNo`, `ConsigneePostalCode`, `ConsigneeCity`, `ConsigneeState`, `ConsigneeAddress1..3`; `countryCode` → `ConsigneeCountryID` + `ConsigneeCountry` = `Countries.CountryName` |
| `packages[]` | `MaVanDon_PCS_DIM` (số **1 kiện**); `Trong_Luong` = cân thực tổng |
| `invoice.exportType` | `Ly_Do_Xuat_Hang` |
| `invoice.items[]` | `MaVanDon_ChiTietHang`; `packageNo` → `Kien` |
| Người tạo | `Customer_Staff_ID = 0`; `CreateUser` như đơn tài khoản chính; nguồn API ghi ở `vietan_openapi.ApiShipment` |

`packageType` (CARTON / BAG / PALLET / WOODEN_CASE) — kiểm tra lại cột lưu loại kiện ở PCS_DIM và giá trị form đang ghi trước khi code.

**Ghi chú làm:**
- Controller riêng `/open/v1` (module Shipments, thư mục `OpenApi/`), scheme xác thực riêng (`OpenApiSignatureHandler`), rate limiter theo `Api_Account`; không dùng cookie / JWT portal. Nonce đệm bộ nhớ 10 phút.
- Chuyển sang backend các kiểm tra hiện chỉ có ở frontend: mã bưu chính AU_AuPost (`au-post-postcodes.json`), DOC > 2 kg → PACK, cảnh báo quá khổ theo hãng (`carrier-limits.ts`) — import Excel dùng chung.
- Tiền tệ hub: Open API **từ chối** (`CURRENCY_MISMATCH`), khác import Excel (tự đổi + cảnh báo).
- `POST /labels` → token ký (HMAC-SHA256, khóa tách từ `OpenApi:SecretKey`, 30 phút, không lưu database) → `GET /open/v1/labels/view/{token}` dựng `OrderDocumentRenderer` với `doc`: BILL_A4 = `bill-a4`, BILL_A4_COPY23 = `bill-a4-23`, BILL_A4_COPY23_ONLY = `bill-a4-23-only`, LABEL_A6 = `label-a6`, INVOICE = `invoice`, CVCK = `cvck`.
- Chống trùng: `reference` duy nhất **kể cả Status 2** (đã hủy); đơn mỗi kiện 1 bill = N dòng cùng `CustomerBill` → coi là 1 đơn. Khóa `sp_getapplock` theo (CustomerID, reference) khi tạo. "Cùng nội dung" = `ApiShipment.ContentHash` (SHA-256 các trường dịch vụ, loại, nước / mã bưu chính / công ty / địa chỉ 1 người nhận, kiện, tổng invoice). Khác → 409 `REFERENCE_CONFLICT`.
- Hủy đơn `DRAFT` qua API = **Status 2** (không xóa hẳn như `DELETE /drafts`) để tra lại thấy `CANCELLED` và giữ `reference`. CS từ chối / xóa nháp nguồn API ở portal cũng về Status 2 (đã chốt 17/12/2026 — nút Xóa ở Đơn nháp đổi hành vi riêng với đơn API). Hủy 1 bill của đơn nhiều bill = hủy mọi dòng cùng `CustomerBill`.
- Hủy đơn đã cấp bill = `TContact` "Portal - Hỗ trợ" chủ đề `DELETE_REQUEST_TOPIC`, `Des01` = bill; CS xóa ở "Đơn đã xóa" (Status 2) → API trả `CANCELLED`. `CANCEL_PENDING` = đã có TContact chưa xử lý cùng bill + chủ đề. `cancelRequest` (GET đơn) đọc TContact mới nhất cùng bill + chủ đề: `Status` 0–2 = PENDING; `Status` 3 mà đơn còn Status 1 = REJECTED (`note` = phản hồi CS cuối trong `Content`); đơn Status 2 = APPROVED.
- Tracking dùng `IOrderTracking` hiện có (Order_Tracking + HUB-EZ / DHL / SPX); giới hạn 6 tháng như khách.
- Sandbox (17/12/2026): không database / site riêng. Khóa `ApiCredential.IsTest = 1` (`apiAccount` = Account + `-TEST`) → mọi kiểm tra như thật nhưng ghi `vietan_openapi.ApiSandboxShipment` (payload nén, bill `T` + 7 số, nhãn chữ "TEST"), không đụng `vietanexpress`; `/sandbox/.../events` chỉ khóa thử; tự xóa sau 30 ngày.
- **Đã code (17/12/2026, `Shipments/OpenApi/`):** xác thực chữ ký (`OpenApiAuthHandler`, secret AES-256-GCM khóa chủ `OpenApi:SecretKey`), `ping` / `services` / `countries` / `postal-codes`, `POST /shipments`, `POST /shipments/batch`, `GET /shipments/{billCode}` · `?id=` · `?reference=`. Khóa thật: body → `OrderPayload` rồi chạy `SaveDraftCommand` → `PrintDraftCommand` (cùng kiểm tra / cấp số như portal); `ApiShipment` Status 9 giữ chỗ trước, khóa `sp_getapplock` theo phiên; in lỗi thì xóa nháp vừa lưu. `id` trả khách = `ApiShipment.Id`. Đơn DRAFT CS in / xóa ở portal được cập nhật lúc khách xem. Mã AU Post đọc chung file `web/src/shared/config/au-post-postcodes.json` (nhúng vào DLL).
- **Phần 3 (17/12/2026):** `POST /labels` + `GET /labels/view/{token}` (không ký; đặt `HttpContext.User` = khách của token rồi chạy `PrintOrdersQuery`; CSP riêng cho trang in; khóa thử dựng đơn từ payload + `OrderPrintModel.BillOverride`, chữ TEST đè, bill A4 chấp nhận dạng `T0000012(-k)` — `BillA4.PrintableBill`). `GET /tracking/{bill}`, `POST /tracking/batch` (dùng `GetOrderEventsQuery`). Hủy: `POST /shipments/{bill}/cancel` → `IOrderCancelRequests` (Identity.Contracts) tạo TContact chủ đề "Yêu cầu xóa đơn" như nút của khách, lưu `ApiShipment.CancelContactId`; `POST /shipments/draft/{id}/cancel` → `MaVanDon.Status 2` (nháp Status 2 không còn ở Đơn nháp — `LegacyOrder.IsUnprinted`). Trạng thái hủy / cấp bill cập nhật lúc khách xem (`OpenApiShipmentStore.SyncAsync`). `POST /sandbox/shipments/{bill}/events`. `OpenApiCleanup` mỗi 6 giờ xóa đơn thử > 30 ngày, nhật ký > 180 ngày.
- **Chưa code:** lọc `/services?countryCode` + cờ `served` (bảng hub → nước chỉ ở frontend), cảnh báo quá khổ theo hãng, `delivered.signer`, giao diện NV / khách. Nút Xóa ở Đơn nháp vẫn xóa hẳn cả nháp đơn API — khách xem thì nhận `CANCELLED` (dòng ApiShipment giữ), không còn chi tiết đơn.
- NV quản lý khóa (quyền `vietan.open-api`, chỉ vai trò Administrator — 17/12/2026): `GET` / `PUT /api/v1/vietan/open-api/customers/{customerId}` (bật / tắt, cấp bill, số thỏa thuận), `POST …/keys` `{ isTest }` (trả secret 1 lần, thu hồi khóa cũ cùng loại), `DELETE …/keys/{credentialId}`. Giao diện ở CRM (vietan_crm, tab "Open API" hồ sơ khách — 17/12/2026): CRM gọi máy-máy bằng header `X-VA-Service-Key` = `OpenApi:CrmServiceKey` (≥ 32 ký tự, trống = tắt) + `X-VA-Staff-Id` = USERS.ID người thao tác (ghi CreatedBy / RevokedBy); JWT nhân viên portal vẫn nhận.
- Cần HTTPS cho tên miền API trước khi mở cho khách (hiện `http://api.vietanexpress.com.vn`).
- Giao diện: NV (Administrator / CS) — trang khách: bật / tắt API, công tắc cấp bill, ghi thỏa thuận, tạo / thu hồi khóa; khách — Tài khoản → Kết nối API: xem `apiAccount`, 4 ký tự cuối, lần dùng cuối, sửa IP cho phép, link tài liệu. Thay phần "API key" giả ở E-commerce → Kết nối.

---

## Checklist cho backend SQL Server

1. Làm đủ các endpoint **Có sẵn** với đúng dạng dữ liệu trên (backend cũ chạy bằng dữ liệu in-memory — bản dự phòng giữ ngoài repo).
2. Làm các endpoint **Mới** — frontend đã gọi sẵn, chỉ cần trả đúng dạng.
3. Lưu `payload` của đơn nháp nguyên vẹn (JSON).
4. Trả lỗi có `message` tiếng Việt; endpoint chưa xong trả 404/501.
5. Chạy `npm run dev` trong `web/` (proxy `/api` → `http://localhost:3000`) để thử toàn bộ giao diện.

### 9.1 Trang dev cho khách — dev.vietanexpress.com.vn (17/12/2026)

App riêng `web/dev-portal/` (Vite, dùng chung `node_modules` của web; `npm run dev:devportal` → :5174, `npm run build:devportal` → `web/dist-dev-portal`, kèm tài liệu `OPEN_API.html` ở `/tai-lieu.html`). Backend `Shipments/DeveloperPortal/`, route `/api/v1/developer/*`.

- **Đăng nhập:** 1 tài khoản = `ApiClient.Account` (nhận cả đuôi `-TEST`) cho cả 2 môi trường; mật khẩu PBKDF2 ở cột `vietan_openapi.ApiClient.PortalPasswordHash`, quản trị cấp mật khẩu tạm ở CRM (`POST /vietan/open-api/customers/{id}/portal-password` → `{ account, password, loginUrl }`, `PortalMustChange` = 1) → khách bắt đổi ở lần đầu. Sai 5 lần / 15 phút → khóa 15 phút. Phiên = token ký HMAC (8 giờ, "Ghi nhớ" 14 ngày) ở header `X-VA-Dev-Token`; đổi / đặt lại mật khẩu làm mọi phiên cũ hết hiệu lực. Token này không gọi được API portal khách.
- **Môi trường:** header `X-VA-Env` = `test` (mặc định) | `live`; môi trường "mở" = có khóa đang dùng (Sandbox cấp trước, quản trị cấp khóa thật sau).
- **Cửa:** `POST auth/login` `{ account, password, remember }` → `{ token, expiresAt, mustChangePassword }` · `POST auth/password` `{ current, new }` (≥ 8 ký tự, có chữ và số) → token mới · `GET me` (khách, thỏa thuận, khóa từng môi trường, IP) · `GET overview` (đơn hôm nay / 30 ngày, request / lỗi 24 giờ, 5 bước bắt đầu nhanh) · `POST keys/reveal` `{ password }` → secret (ghi nhật ký endpoint 16) · `POST keys/test/rotate` (khách tự cấp lại khóa Sandbox; khóa thật chỉ quản trị) · `POST ips` `{ cidr, note }` / `DELETE ips?cidr=` (tối đa 20, dùng chung 2 môi trường) · `GET shipments?q&status&from&to&page` (20 / trang; thật 6 tháng) · `GET shipments/{id}` · `GET tracking/{bill}` · `POST labels` · `POST shipments/{bill}/cancel` · `POST shipments/draft/{id}/cancel` · `POST sandbox/{bill}/events` · `GET logs?errors&date&q&page` (50 / trang) · `POST live-request` `{ note }` → yêu cầu hỗ trợ chủ đề "Open API" (`TContact`). Các cửa đơn / nhãn / hủy dùng lại use case Open API, trả khung `{ code, message, data, errors }`.
- **"Đăng ký kết nối API"** ở màn đăng nhập gửi `/public/contact` (form liên hệ); "Quên mật khẩu" chưa tự làm được — khách liên hệ, quản trị đặt lại ở CRM.
- **Triển khai:** site IIS mới `dev.vietanexpress.com.vn` (file tĩnh `dist-dev-portal`, SPA); build đặt `VITE_API_BASE_URL` = địa chỉ API, `VITE_OPEN_API_URL` = `…/open/v1`; backend thêm origin vào `Cors:AllowedOrigins`, `OpenApi:DevPortalUrl`; dev hệ thống chạy `backend/scripts/update-2026-12-17-openapi-dev-portal.sql` trên `vietan_openapi`.
