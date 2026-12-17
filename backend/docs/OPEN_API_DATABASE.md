# Database Open API — `vietan_openapi`

Thiết kế dữ liệu cho Open API khách kết nối tạo bill (tài liệu API: `web/docs/OPEN_API.md`, nội bộ: `web/docs/API_CONTRACT.md` §9). Dự thảo 17/12/2026 — chưa tạo.

## 1. Nguyên tắc

| Mục | Quy ước |
|---|---|
| Phạm vi | `vietan_openapi` chỉ giữ dữ liệu **riêng của Open API**: khách được bật, khóa, IP, đơn tạo qua API, nhật ký. **Vận đơn vẫn ghi `vietanexpress.dbo.MaVanDon`** + 2 bảng chi tiết — phần mềm cũ, CMS, in bill, kho, tracking đọc ở đó. `vietanexpress` không thêm bảng / cột nào |
| Liên kết sang `vietanexpress` | Chỉ lưu khóa (`CustomerId`, `MaVanDonId`, `ContactId`), **không FK chéo database** (SQL Server không hỗ trợ). Toàn vẹn do code bảo đảm; không join chéo database trên đường request |
| Tên | Bảng PascalCase số ít, tiếng Anh (`ApiClient`); khóa chính `Id`; khóa ngoại `<Bảng>Id`; index `IX_<Bảng>_<Cột>`, unique `UX_…`, check `CK_…` |
| Kiểu dữ liệu | Hẹp nhất đủ dùng: trạng thái `tinyint` + `CHECK`; chuỗi ASCII (mã, IP, mã bill) `varchar`; chỉ chữ có tiếng Việt mới `nvarchar`; thời gian `datetime2(0)` (giây) / `datetime2(3)` (nhật ký); không dùng `datetime`, `nvarchar(max)` |
| Giờ | **UTC** toàn bộ (`SYSUTCDATETIME()`); API đổi sang `+07:00` khi trả |
| Cập nhật đồng thời | Bảng sửa được có `RowVer rowversion`; đổi trạng thái bằng `UPDATE … WHERE Status = @cũ` (không đọc rồi ghi) |
| Không lưu | Body request / response (dữ liệu cá nhân, tốn chỗ — đơn đã có ở `MaVanDon`); nonce và bộ đếm tần suất (bộ nhớ backend, 10 phút) |
| Collation | Trùng `vietanexpress` |
| Sandbox | **Trong chính database này** (17/12/2026): khóa thử `ApiCredential.IsTest = 1` + bảng `ApiSandboxShipment`. Đơn gửi bằng khóa thử không ghi `MaVanDon`, không qua kho / CMS |

## 2. Sơ đồ

```
ApiClient 1 ──< ApiCredential        (khóa; tối đa 1 khóa hoạt động)
ApiClient 1 ──< ApiClientIp          (IP được phép)
ApiClient 1 ──< ApiShipment 1 ──< ApiShipmentBill   (đơn API thật → các bill)
ApiClient 1 ──< ApiSandboxShipment                  (đơn gửi bằng khóa thử)
ApiClient 1 ──< ApiRequestLog >── ApiEndpoint, ApiResultCode (danh mục)

ApiClient.CustomerId      → vietanexpress.dbo.TCustomer.CustomerID
ApiShipment.MaVanDonId    → vietanexpress.dbo.MaVanDon.ID (dòng gốc lúc tạo)
ApiShipmentBill.MaVanDonId→ vietanexpress.dbo.MaVanDon.ID (từng bill)
ApiShipment.CancelContactId → vietanexpress.dbo.TContact.ID (yêu cầu hủy)
```

## 3. Bảng

### 3.1 `ApiClient` — khách được bật Open API (1 dòng / khách)

| Cột | Kiểu | Null | Mô tả |
|---|---|---|---|
| `Id` | int identity | | PK |
| `CustomerId` | int | | `TCustomer.CustomerID`, **unique** |
| `Account` | varchar(20) | | `apiAccount` gửi ở header (`VA` + CustomerId), **unique** |
| `Status` | tinyint | | 1 hoạt động · 2 tạm khóa |
| `IssueBill` | bit | | 1 cấp bill luôn · 0 lưu chờ CS duyệt |
| `RatePerMinute` | smallint | | Mặc định 120 |
| `AgreementNo` | nvarchar(100) | | Số thỏa thuận đã ký — bắt buộc khi bật |
| `AgreementDate` | date | | |
| `CreatedBy` / `UpdatedBy` | int | / có | `USERS.ID` |
| `CreatedAt` / `UpdatedAt` | datetime2(0) | / có | |
| `RowVer` | rowversion | | |

### 3.2 `ApiCredential` — khóa (giữ lịch sử thu hồi)

| Cột | Kiểu | Null | Mô tả |
|---|---|---|---|
| `Id` | int identity | | PK |
| `ClientId` | int | | FK `ApiClient` |
| `SecretCipher` | varbinary(256) | | Secret **mã hóa** AES-256-GCM bằng khóa chủ `OpenApi:SecretKey` (user-secrets / web.config; nonce 12 + tag 16 + bản mã) — HMAC cần secret gốc nên không băm |
| `SecretLast4` | char(4) | | Hiện cho khách / NV |
| `IsTest` | bit | | 1 khóa thử (sandbox) · 0 khóa thật |
| `Status` | tinyint | | 1 hoạt động · 0 đã thu hồi |
| `CreatedBy` / `CreatedAt` | int / datetime2(0) | | |
| `RevokedBy` / `RevokedAt` | int / datetime2(0) | có | |
| `LastUsedAt` | datetime2(0) | có | Ghi **tối đa 5 phút / lần** (không ghi mỗi request — tránh điểm nóng) |

Unique có lọc `(ClientId, IsTest) WHERE Status = 1` → mỗi khách tối đa 1 khóa thật + 1 khóa thử hoạt động; cấp lại = thu hồi rồi thêm dòng mới trong 1 transaction.

### 3.3 `ApiClientIp` — IP được phép (không có dòng = mọi IP)

| Cột | Kiểu | Mô tả |
|---|---|---|
| `ClientId` | int | FK, PK (`ClientId`, `Cidr`) |
| `Cidr` | varchar(43) | `203.0.113.10/32`, IPv6 tối đa 43 ký tự |
| `Note` | nvarchar(100) null | |
| `CreatedAt` | datetime2(0) | |

Tách bảng thay vì chuỗi `"ip1,ip2"`: sửa / xóa từng IP, không phải tách chuỗi mỗi request (danh sách nạp vào bộ nhớ cùng khóa).

### 3.4 `ApiShipment` — đơn tạo qua API (1 dòng / `reference`)

| Cột | Kiểu | Null | Mô tả |
|---|---|---|---|
| `Id` | int identity | | PK — là `id` trả cho khách |
| `ClientId` | int | | FK |
| `Reference` | nvarchar(50) | | Mã đơn của khách. **Unique (`ClientId`, `Reference`) vĩnh viễn**, kể cả đã hủy |
| `ContentHash` | binary(32) | | SHA-256 các trường "cùng nội dung" (OPEN_API.md §5.4) đã chuẩn hóa → so trùng / `REFERENCE_CONFLICT` không cần đọc `MaVanDon` |
| `MaVanDonId` | int | có | Dòng `MaVanDon` gốc lúc tạo (null khi đang tạo) |
| `Status` | tinyint | | 0 DRAFT · 1 ISSUED · 2 CANCELLED · 9 đang tạo (chưa ghi xong `MaVanDon`) |
| `CancelStatus` | tinyint | có | null chưa yêu cầu · 1 PENDING · 2 REJECTED · 3 APPROVED |
| `CancelContactId` | int | có | `TContact.ID` của yêu cầu hủy gần nhất |
| `CredentialId` | int | | FK `ApiCredential` — khóa nào tạo |
| `CreatedAt` | datetime2(0) | | |
| `IssuedAt` / `CancelledAt` | datetime2(0) | có | |
| `RowVer` | rowversion | | |

`Status` / `CancelStatus` là bản sao trạng thái để trả nhanh; nguồn gốc vẫn là `MaVanDon.Status` và `TContact.Status`. Đồng bộ lại khi đọc đơn (`GET /shipments`) và bằng tác vụ nền 15 phút cho đơn `DRAFT` / `PENDING` (CS duyệt / xóa ở portal hay phần mềm cũ).

### 3.5 `ApiShipmentBill` — các bill của đơn (N bill khi hub mỗi kiện 1 bill)

| Cột | Kiểu | Mô tả |
|---|---|---|
| `ShipmentId` | int | FK, PK (`ShipmentId`, `PackageNo`) |
| `PackageNo` | smallint | 1..N (bill thường: 1) |
| `BillCode` | varchar(20) | `MaVanDon.OrderNumber`, **unique** — tra `GET /shipments/{billCode}`, tracking batch, hủy |
| `MaVanDonId` | int | Dòng `MaVanDon` của bill |

Chỉ thêm dòng khi cấp bill (đơn `DRAFT` chưa có dòng). Hủy 1 bill → tìm `ShipmentId` qua `BillCode` → hủy mọi dòng cùng đơn.

### 3.5b `ApiSandboxShipment` — đơn gửi bằng khóa thử

| Cột | Kiểu | Null | Mô tả |
|---|---|---|---|
| `Id` | int identity | | PK — `id` trả cho khách |
| `ClientId` | int | | FK `ApiClient` (xóa khách thì xóa theo) |
| `Reference` | nvarchar(50) | | Unique (`ClientId`, `Reference`) — riêng với đơn thật, khách thử không chiếm mã đơn thật |
| `ContentHash` | binary(32) | | Như `ApiShipment` |
| `BillCode` | cột tính, lưu sẵn | | `T` + 7 số theo `Id` (`T0000001`) — không bao giờ trùng bill thật, unique |
| `Pieces` | smallint | | Số kiện |
| `Status` | tinyint | | 0 DRAFT · 1 ISSUED · 2 CANCELLED |
| `TrackingStatus` | tinyint | | 1 CREATED · 2 RECEIVED · 3 IN_TRANSIT · 4 DELIVERED · 5 CANCEL_REQUESTED · 6 CANCELLED |
| `CancelStatus` | tinyint | có | Như `ApiShipment` |
| `Payload` | varbinary(max) | | `COMPRESS(JSON body)` — để trả lại khi xem đơn, in nhãn thử |
| `Events` | varbinary(max) | có | `COMPRESS(JSON mảng sự kiện)` do API giả lập hành trình thêm |
| `CreatedAt` / `UpdatedAt` | datetime2(0) | / có | |

Một bảng duy nhất cho sandbox: đơn thử không cần chuẩn hóa ra kiện / hàng / bill riêng vì không ai báo cáo trên đó. Đơn thử nhiều kiện ở hub mỗi kiện 1 bill: `billCodes` = `BillCode` + `-1..N` (`T0000001-1`). **Tự xóa sau 30 ngày** (tác vụ đêm theo `IX_ApiSandboxShipment_CreatedAt`).

### 3.6 `ApiRequestLog` — nhật ký request (chỉ thêm, nén PAGE)

| Cột | Kiểu | Null | Mô tả |
|---|---|---|---|
| `Id` | bigint identity | | PK clustered (tăng dần = theo giờ, thêm cuối không phân mảnh) |
| `RequestId` | uniqueidentifier | | `requestId` trả khách |
| `At` | datetime2(3) | | |
| `ClientId` | int | có | null khi sai tài khoản |
| `IsTest` | bit | | Request bằng khóa thử |
| `EndpointId` | tinyint | | FK `ApiEndpoint` |
| `ResultCodeId` | tinyint | | FK `ApiResultCode` |
| `HttpStatus` | smallint | | |
| `DurationMs` | int | | |
| `ClientIp` | varbinary(16) | | IP dạng byte (4 / 16) |
| `ShipmentId` | int | có | Đơn liên quan (tạo / hủy / xem 1 đơn) |
| `ItemCount` | smallint | có | Số đơn / bill trong batch |
| `ErrorDetail` | nvarchar(1000) | có | Chỉ khi lỗi: tóm tắt `errors[]` (không chứa dữ liệu cá nhân) |

Mỗi dòng ~70 byte → 1 triệu request ≈ 70 MB trước nén. Giữ **180 ngày**, tác vụ đêm xóa theo lô 5.000 dòng.

### 3.7 Danh mục

| Bảng | Cột |
|---|---|
| `ApiEndpoint` | `Id` tinyint PK, `Code` varchar(40) unique (`shipments.create`, `labels.create`…) |
| `ApiResultCode` | `Id` tinyint PK, `Code` varchar(40) unique (`SUCCESS`, `VALIDATION_ERROR`…), `HttpStatus` smallint |

Nạp sẵn bằng script; nhật ký lưu số 1 byte thay vì chuỗi 20–40 byte mỗi dòng.

## 4. Đường đọc / ghi nóng và index

| Việc | Truy vấn | Index |
|---|---|---|
| Xác thực mỗi request | `ApiClient` theo `Account` + khóa hoạt động + IP | `UX_ApiClient_Account`; **đệm bộ nhớ 1 phút**, thu hồi / khóa thì xóa đệm ngay |
| Tạo đơn — kiểm trùng | `ApiShipment` theo (`ClientId`, `Reference`) | `UX_ApiShipment_Client_Reference` INCLUDE (`ContentHash`, `Status`) — trả đơn cũ không cần đọc thêm |
| Tạo đồng thời | `sp_getapplock` khóa `openapi:{ClientId}:{Reference}` trong transaction | |
| Xem / hủy / nhãn theo bill | `ApiShipmentBill` theo `BillCode` | `UX_ApiShipmentBill_BillCode` |
| Đồng bộ trạng thái nền | Đơn `Status` 0 / 9 và đơn `CancelStatus = 1` | 2 index có lọc `IX_ApiShipment_Draft`, `IX_ApiShipment_CancelPending` (index lọc không nhận `OR`) |
| CS tra nhật ký khách | `ApiRequestLog` theo `ClientId`, giờ | `IX_ApiRequestLog_Client_At` (`ClientId`, `At` DESC) |
| Tra theo `requestId` | | `IX_ApiRequestLog_RequestId` |

## 5. Script tạo (dự thảo)

Nguồn: `backend/scripts/create-vietan-openapi.sql` (đã chạy trên laptop 17/12/2026).

```sql
/*
  Tạo database Open API `vietan_openapi` (thiết kế: backend/docs/OPEN_API_DATABASE.md).
  Laptop: chạy cả file. Máy chủ: dev chạy; đổi COLLATE cho trùng collation của database vietanexpress trên máy chủ.
  Chỉ 1 database API; sandbox = khóa IsTest + bảng ApiSandboxShipment trong chính database này (17/12/2026).
  Chạy lại khi bảng đã có: script dừng, không xóa dữ liệu.
*/
IF DB_ID(N'vietan_openapi') IS NULL
    CREATE DATABASE vietan_openapi COLLATE SQL_Latin1_General_CP1_CI_AS;
GO
-- SQL Express mặc định AUTO_CLOSE ON: database đóng khi rảnh, request đầu chậm.
ALTER DATABASE vietan_openapi SET AUTO_CLOSE OFF;
GO
USE vietan_openapi;
GO
IF OBJECT_ID(N'dbo.ApiClient') IS NOT NULL
BEGIN
    RAISERROR(N'vietan_openapi đã có bảng — bỏ qua.', 10, 1);
    SET NOEXEC ON;
END
GO
SET XACT_ABORT ON;
BEGIN TRAN;

CREATE TABLE dbo.ApiClient (
    Id             int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ApiClient PRIMARY KEY,
    CustomerId     int           NOT NULL,
    Account        varchar(20)   NOT NULL,
    Status         tinyint       NOT NULL CONSTRAINT DF_ApiClient_Status DEFAULT (1),
    IssueBill      bit           NOT NULL CONSTRAINT DF_ApiClient_IssueBill DEFAULT (1),
    RatePerMinute  smallint      NOT NULL CONSTRAINT DF_ApiClient_Rate DEFAULT (120),
    AgreementNo    nvarchar(100) NOT NULL,
    AgreementDate  date          NOT NULL,
    CreatedBy      int           NOT NULL,
    CreatedAt      datetime2(0)  NOT NULL CONSTRAINT DF_ApiClient_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedBy      int           NULL,
    UpdatedAt      datetime2(0)  NULL,
    RowVer         rowversion    NOT NULL,
    CONSTRAINT UX_ApiClient_CustomerId UNIQUE (CustomerId),
    CONSTRAINT UX_ApiClient_Account UNIQUE (Account),
    CONSTRAINT CK_ApiClient_Status CHECK (Status IN (1, 2)),
    CONSTRAINT CK_ApiClient_Rate CHECK (RatePerMinute BETWEEN 1 AND 6000)
);

CREATE TABLE dbo.ApiCredential (
    Id            int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ApiCredential PRIMARY KEY,
    ClientId      int            NOT NULL CONSTRAINT FK_ApiCredential_Client REFERENCES dbo.ApiClient (Id),
    SecretCipher  varbinary(256) NOT NULL,
    SecretLast4   char(4)        NOT NULL,
    IsTest        bit            NOT NULL CONSTRAINT DF_ApiCredential_IsTest DEFAULT (0),
    Status        tinyint        NOT NULL CONSTRAINT DF_ApiCredential_Status DEFAULT (1),
    CreatedBy     int            NOT NULL,
    CreatedAt     datetime2(0)   NOT NULL CONSTRAINT DF_ApiCredential_CreatedAt DEFAULT (SYSUTCDATETIME()),
    RevokedBy     int            NULL,
    RevokedAt     datetime2(0)   NULL,
    LastUsedAt    datetime2(0)   NULL,
    CONSTRAINT CK_ApiCredential_Status CHECK (Status IN (0, 1)),
    CONSTRAINT CK_ApiCredential_Revoked CHECK ((Status = 1 AND RevokedAt IS NULL) OR (Status = 0 AND RevokedAt IS NOT NULL))
);
CREATE UNIQUE INDEX UX_ApiCredential_Active ON dbo.ApiCredential (ClientId, IsTest) WHERE Status = 1;

CREATE TABLE dbo.ApiClientIp (
    ClientId   int           NOT NULL CONSTRAINT FK_ApiClientIp_Client REFERENCES dbo.ApiClient (Id) ON DELETE CASCADE,
    Cidr       varchar(43)   NOT NULL,
    Note       nvarchar(100) NULL,
    CreatedAt  datetime2(0)  NOT NULL CONSTRAINT DF_ApiClientIp_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_ApiClientIp PRIMARY KEY (ClientId, Cidr)
);

CREATE TABLE dbo.ApiShipment (
    Id               int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ApiShipment PRIMARY KEY,
    ClientId         int           NOT NULL CONSTRAINT FK_ApiShipment_Client REFERENCES dbo.ApiClient (Id),
    Reference        nvarchar(50)  NOT NULL,
    ContentHash      binary(32)    NOT NULL,
    MaVanDonId       int           NULL,
    Status           tinyint       NOT NULL,
    CancelStatus     tinyint       NULL,
    CancelContactId  int           NULL,
    CredentialId     int           NOT NULL CONSTRAINT FK_ApiShipment_Credential REFERENCES dbo.ApiCredential (Id),
    CreatedAt        datetime2(0)  NOT NULL CONSTRAINT DF_ApiShipment_CreatedAt DEFAULT (SYSUTCDATETIME()),
    IssuedAt         datetime2(0)  NULL,
    CancelledAt      datetime2(0)  NULL,
    RowVer           rowversion    NOT NULL,
    CONSTRAINT CK_ApiShipment_Status CHECK (Status IN (0, 1, 2, 9)),
    CONSTRAINT CK_ApiShipment_MaVanDon CHECK (Status = 9 OR MaVanDonId IS NOT NULL),
    CONSTRAINT CK_ApiShipment_CancelStatus CHECK (CancelStatus IS NULL OR CancelStatus IN (1, 2, 3))
);
CREATE UNIQUE INDEX UX_ApiShipment_Client_Reference ON dbo.ApiShipment (ClientId, Reference) INCLUDE (ContentHash, Status);
CREATE INDEX IX_ApiShipment_Draft ON dbo.ApiShipment (Id) INCLUDE (MaVanDonId) WHERE Status IN (0, 9);
CREATE INDEX IX_ApiShipment_CancelPending ON dbo.ApiShipment (Id) INCLUDE (CancelContactId) WHERE CancelStatus = 1;

CREATE TABLE dbo.ApiShipmentBill (
    ShipmentId  int          NOT NULL CONSTRAINT FK_ApiShipmentBill_Shipment REFERENCES dbo.ApiShipment (Id),
    PackageNo   smallint     NOT NULL,
    BillCode    varchar(20)  NOT NULL,
    MaVanDonId  int          NOT NULL,
    CONSTRAINT PK_ApiShipmentBill PRIMARY KEY (ShipmentId, PackageNo),
    CONSTRAINT UX_ApiShipmentBill_BillCode UNIQUE (BillCode),
    CONSTRAINT CK_ApiShipmentBill_PackageNo CHECK (PackageNo >= 1)
);

-- Đơn tạo bằng khóa thử: không ghi vietanexpress.MaVanDon, giữ trọn trong bảng này; tự xóa sau 30 ngày.
CREATE TABLE dbo.ApiSandboxShipment (
    Id              int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ApiSandboxShipment PRIMARY KEY,
    ClientId        int            NOT NULL CONSTRAINT FK_ApiSandboxShipment_Client REFERENCES dbo.ApiClient (Id) ON DELETE CASCADE,
    Reference       nvarchar(50)   NOT NULL,
    ContentHash     binary(32)     NOT NULL,
    BillCode        AS ('T' + RIGHT('000000' + CAST(Id AS varchar(10)), 7)) PERSISTED,
    Pieces          smallint       NOT NULL,
    Status          tinyint        NOT NULL,
    TrackingStatus  tinyint        NOT NULL CONSTRAINT DF_ApiSandboxShipment_Tracking DEFAULT (1),
    CancelStatus    tinyint        NULL,
    Payload         varbinary(max) NOT NULL,
    Events          varbinary(max) NULL,
    CreatedAt       datetime2(0)   NOT NULL CONSTRAINT DF_ApiSandboxShipment_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt       datetime2(0)   NULL,
    CONSTRAINT CK_ApiSandboxShipment_Status CHECK (Status IN (0, 1, 2)),
    CONSTRAINT CK_ApiSandboxShipment_Tracking CHECK (TrackingStatus BETWEEN 1 AND 6),
    CONSTRAINT CK_ApiSandboxShipment_CancelStatus CHECK (CancelStatus IS NULL OR CancelStatus IN (1, 2, 3)),
    CONSTRAINT CK_ApiSandboxShipment_Pieces CHECK (Pieces >= 1)
);
CREATE UNIQUE INDEX UX_ApiSandboxShipment_Client_Reference ON dbo.ApiSandboxShipment (ClientId, Reference) INCLUDE (ContentHash, Status);
CREATE UNIQUE INDEX UX_ApiSandboxShipment_BillCode ON dbo.ApiSandboxShipment (BillCode);
CREATE INDEX IX_ApiSandboxShipment_CreatedAt ON dbo.ApiSandboxShipment (CreatedAt);

CREATE TABLE dbo.ApiEndpoint (
    Id    tinyint     NOT NULL CONSTRAINT PK_ApiEndpoint PRIMARY KEY,
    Code  varchar(40) NOT NULL CONSTRAINT UX_ApiEndpoint_Code UNIQUE
);

CREATE TABLE dbo.ApiResultCode (
    Id          tinyint     NOT NULL CONSTRAINT PK_ApiResultCode PRIMARY KEY,
    Code        varchar(40) NOT NULL CONSTRAINT UX_ApiResultCode_Code UNIQUE,
    HttpStatus  smallint    NOT NULL
);

CREATE TABLE dbo.ApiRequestLog (
    Id            bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_ApiRequestLog PRIMARY KEY,
    RequestId     uniqueidentifier NOT NULL,
    At            datetime2(3)     NOT NULL,
    ClientId      int              NULL,
    IsTest        bit              NOT NULL,
    EndpointId    tinyint          NOT NULL CONSTRAINT FK_ApiRequestLog_Endpoint REFERENCES dbo.ApiEndpoint (Id),
    ResultCodeId  tinyint          NOT NULL CONSTRAINT FK_ApiRequestLog_Result REFERENCES dbo.ApiResultCode (Id),
    HttpStatus    smallint         NOT NULL,
    DurationMs    int              NOT NULL,
    ClientIp      varbinary(16)    NOT NULL,
    ShipmentId    int              NULL,
    ItemCount     smallint         NULL,
    ErrorDetail   nvarchar(1000)   NULL
) WITH (DATA_COMPRESSION = PAGE);
CREATE INDEX IX_ApiRequestLog_Client_At ON dbo.ApiRequestLog (ClientId, At DESC) WITH (DATA_COMPRESSION = PAGE);
CREATE INDEX IX_ApiRequestLog_RequestId ON dbo.ApiRequestLog (RequestId) WITH (DATA_COMPRESSION = PAGE);

-- Danh mục endpoint (Id cố định, code backend dùng hằng số trùng).
INSERT dbo.ApiEndpoint (Id, Code) VALUES
 (0, 'unknown'), (1, 'ping'), (2, 'services.list'), (3, 'countries.list'), (4, 'postal.lookup'),
 (5, 'shipments.create'), (6, 'shipments.batch'), (7, 'shipments.get'), (8, 'labels.create'), (9, 'labels.view'),
 (10, 'tracking.get'), (11, 'tracking.batch'), (12, 'shipments.cancel'), (13, 'shipments.draft.cancel'), (14, 'sandbox.events');

-- Mã kết quả (OPEN_API.md mục 7).
INSERT dbo.ApiResultCode (Id, Code, HttpStatus) VALUES
 (1, 'SUCCESS', 200), (2, 'VALIDATION_ERROR', 400), (3, 'INVALID_JSON', 400), (4, 'DUPLICATE_IN_BATCH', 400),
 (5, 'ACCOUNT_INVALID', 401), (6, 'SIGNATURE_INVALID', 401), (7, 'TIMESTAMP_EXPIRED', 401), (8, 'NONCE_REUSED', 401),
 (9, 'IP_NOT_ALLOWED', 403), (10, 'API_DISABLED', 403), (11, 'NOT_FOUND', 404),
 (12, 'REFERENCE_CONFLICT', 409), (13, 'ALREADY_SHIPPED', 409), (14, 'CANCEL_PENDING', 409), (15, 'ALREADY_CANCELLED', 409), (16, 'NOT_ISSUED', 409),
 (17, 'PAYLOAD_TOO_LARGE', 413),
 (18, 'SERVICE_NOT_FOUND', 422), (19, 'SERVICE_NOT_AVAILABLE', 422), (20, 'POSTCODE_NOT_SERVED', 422), (21, 'CURRENCY_MISMATCH', 422),
 (22, 'INVOICE_REQUIRED', 422), (23, 'PACKAGE_NO_REQUIRED', 422), (24, 'SHIPPER_PROFILE_INCOMPLETE', 422),
 (25, 'RATE_LIMITED', 429), (26, 'INTERNAL_ERROR', 500), (27, 'SERVICE_UNAVAILABLE', 503);

COMMIT;
GO
SET NOEXEC OFF;
GO
```

`ApiRequestLog.ClientId` / `ShipmentId` cố ý không FK: nhật ký ghi cả request sai tài khoản và không được chặn khi xóa dữ liệu khác; FK trên bảng ghi nhiều nhất cũng làm chậm insert.

## 6. Ghi chú làm

- Backend: `OpenApiDbContext` riêng (module Shipments, thư mục `OpenApi/`), chuỗi kết nối `ConnectionStrings:OpenApi` (user-secrets / web.config). Migration EF sinh script; **máy chủ do dev chạy** (không tự áp).
- Tạo đơn: `MaVanDon` (DbContext cũ) và `ApiShipment` (DbContext mới) ở 2 database → không chung transaction. Thứ tự: giữ `sp_getapplock` → thêm `ApiShipment` **Status 9** (giữ chỗ `reference`) → ghi `MaVanDon` (+ cấp bill) → cập nhật `ApiShipment` sang 0 / 1 kèm `MaVanDonId` + `ApiShipmentBill`. Đứt giữa chừng: lần gửi lại cùng `reference` gặp Status 9 thì tìm `MaVanDon` theo `CustomerID` + `CustomerBill` — có thì hoàn tất dòng `ApiShipment`, không có thì ghi lại `MaVanDon`. Tác vụ nền 15 phút xử lý dòng Status 9 quá 5 phút theo cùng cách.
- `ContentHash`: chuẩn hóa (bỏ khoảng trắng đầu / cuối, chữ in hoa, số cân / kích thước 2 số lẻ, kiện xếp theo thứ tự gửi) rồi SHA-256 — cùng hàm cho lúc tạo và lúc so.
- Ước lượng: 1.000 đơn / ngày ≈ 365k dòng `ApiShipment` / năm (~40 MB), `ApiRequestLog` ~5–10 request / đơn → giữ 180 ngày ≈ 1–2 triệu dòng (~100 MB sau nén) — SQL Express (giới hạn 10 GB / database) dư.
