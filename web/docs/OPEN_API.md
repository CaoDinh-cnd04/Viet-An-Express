# Việt An Express Open API — Tài liệu tích hợp tạo vận đơn

| Mục | Giá trị |
|---|---|
| Phiên bản tài liệu | 1.0 (dự thảo) — 17/12/2026 |
| Phiên bản API | `v1` |
| Đối tượng | Lập trình viên của khách hàng / đối tác kết nối hệ thống (website, ERP, phần mềm kho) để tạo vận đơn quốc tế tại Việt An Express |
| Liên hệ kỹ thuật | Bộ phận CS Việt An Express — support@vietanexpress.com |

---

## Mục lục

1. [Giới thiệu](#1-giới-thiệu)
2. [Quy trình kết nối](#2-quy-trình-kết-nối)
3. [Môi trường](#3-môi-trường)
4. [Xác thực và chữ ký](#4-xác-thực-và-chữ-ký)
5. [Quy ước chung](#5-quy-ước-chung)
6. [Danh sách API](#6-danh-sách-api)
   - 6.1 [Kiểm tra kết nối](#61-kiểm-tra-kết-nối)
   - 6.2 [Danh mục dịch vụ](#62-danh-mục-dịch-vụ)
   - 6.3 [Danh mục quốc gia](#63-danh-mục-quốc-gia)
   - 6.4 [Tra mã bưu chính](#64-tra-mã-bưu-chính)
   - 6.5 [Tạo vận đơn](#65-tạo-vận-đơn)
   - 6.6 [Tạo nhiều vận đơn](#66-tạo-nhiều-vận-đơn)
   - 6.7 [Xem vận đơn](#67-xem-vận-đơn)
   - 6.8 [Lấy nhãn và chứng từ in](#68-lấy-nhãn-và-chứng-từ-in)
   - 6.9 [Tra hành trình](#69-tra-hành-trình)
   - 6.10 [Hủy vận đơn](#610-hủy-vận-đơn)
   - 6.11 [Giả lập hành trình (chỉ khóa thử)](#611-giả-lập-hành-trình-chỉ-khóa-thử)
7. [Mã lỗi](#7-mã-lỗi)
8. [Phụ lục](#8-phụ-lục)
9. [Câu hỏi thường gặp](#9-câu-hỏi-thường-gặp)
10. [Lịch sử thay đổi](#10-lịch-sử-thay-đổi)

---

## 1. Giới thiệu

Open API cho phép hệ thống của khách hàng:

- lấy danh mục dịch vụ (hãng → hub), quốc gia, kiểm tra mã bưu chính;
- tạo vận đơn (từng đơn hoặc tối đa 100 đơn / lần) và nhận số bill Việt An ngay;
- lấy nhãn / chứng từ in: vận đơn A4, nhãn A6 dán kiện, invoice, công văn cam kết;
- tra hành trình;
- hủy vận đơn.

Mọi request và response dùng **JSON, mã hóa UTF-8**, qua **HTTPS**.

### 1.1 Thuật ngữ

| Thuật ngữ | Nghĩa |
|---|---|
| `apiAccount` | Mã tài khoản API Việt An cấp cho khách (ví dụ `VA201008`) |
| `secret` | Khóa bí mật dùng để ký request. Chỉ hiện **một lần** khi cấp — khách tự lưu, không gửi kèm request |
| Bill / `billCode` | Số vận đơn Việt An (7 chữ số, ví dụ `6156980`) — in trên nhãn, dùng để tra hành trình |
| `reference` | Mã đơn của khách (mã đơn hàng, PO…). Duy nhất trong tài khoản — dùng để chống tạo trùng |
| Hãng (`carrier`) / Hub (`hub`) | Dịch vụ vận chuyển: hãng (ví dụ `DHL`, `Chuyên tuyến`) và tuyến / hub của hãng đó (ví dụ `Singapore`) |
| Cân tính cước | `max(cân thực, cân quy đổi)` — xem [Phụ lục 8.4](#84-quy-tắc-cân-tính-cước) |

---

## 2. Quy trình kết nối

| Bước | Việc | Ai làm |
|---|---|---|
| 1 | Ký thỏa thuận sử dụng Open API (kèm Điều khoản dịch vụ Việt An Express đang áp dụng) | Khách + Việt An |
| 2 | Cấp **khóa thử** (`apiAccount` dạng `VA201008-TEST` + `secret`) | Việt An |
| 3 | Tích hợp bằng khóa thử, chạy đủ các trường hợp ở [Phụ lục 8.7](#87-danh-sách-kiểm-thử-trước-khi-chạy-thật) | Khách |
| 4 | Nghiệm thu: gửi danh sách số bill thử (`T…`) cho CS kiểm tra | Khách + Việt An |
| 5 | Cấp **khóa thật** (`VA201008` + `secret` khác); khách đổi khóa, giữ nguyên URL | Việt An |

Danh sách IP được phép (không bắt buộc): khách tự khai IP máy chủ sẽ gọi API ở trang **Tài khoản → Kết nối API** trên portal Việt An. Có khai thì Việt An chỉ nhận request từ các IP đó; để trống = nhận mọi IP.

Khóa bị lộ: báo CS ngay để thu hồi và cấp khóa mới. Khóa cũ hết hiệu lực ngay khi thu hồi.

---

## 3. Môi trường

Một URL duy nhất: `https://api.vietanexpress.com.vn/open/v1`. **Khóa quyết định môi trường:**

| Khóa | `apiAccount` | Đơn tạo ra |
|---|---|---|
| Khóa thử (sandbox) | `VA201008-TEST` | Đơn thử: số bill bắt đầu bằng `T` (`T0000001`; hub mỗi kiện 1 bill: `T0000001-1`, `T0000001-2`…), mã yêu cầu hủy `TEST-…`, nhãn in chữ "TEST", **không có giá trị vận chuyển**, không vào kho, không hiện trên portal. Tự xóa sau 30 ngày |
| Khóa thật | `VA201008` | Đơn thật — tạo xong là đơn đi được |

Hai khóa có `secret` khác nhau. Mọi API (danh mục, kiểm tra dữ liệu, chống trùng, lỗi) chạy giống hệt nhau ở 2 khóa; `reference` của đơn thử không chiếm `reference` đơn thật. Riêng khóa thử dùng thêm được [6.11](#611-giả-lập-hành-trình-chỉ-khóa-thử) để giả lập hành trình.

---

## 4. Xác thực và chữ ký

Mọi request (kể cả `GET`) gửi 4 header sau:

| Header | Bắt buộc | Mô tả |
|---|---|---|
| `X-VA-Account` | có | `apiAccount` |
| `X-VA-Timestamp` | có | Thời điểm gửi, Unix time **mili giây** (ví dụ `1797483600000`). Lệch giờ máy chủ Việt An quá **5 phút** → từ chối |
| `X-VA-Nonce` | có | Chuỗi ngẫu nhiên 16–64 ký tự (khuyến nghị UUID), **không dùng lại** trong 10 phút |
| `X-VA-Signature` | có | Chữ ký, cách tính dưới đây |
| `Content-Type` | khi có body | `application/json; charset=utf-8` |

### 4.1 Cách tính chữ ký

1. Ghép chuỗi cần ký, các phần nối bằng ký tự xuống dòng `\n` (LF):

   ```
   {X-VA-Timestamp}\n{X-VA-Nonce}\n{METHOD}\n{PATH}\n{BODY}
   ```

   - `METHOD`: chữ in hoa — `GET`, `POST`.
   - `PATH`: đường dẫn **kể cả** `/open/v1` và query string, đúng như gửi đi. Ví dụ `/open/v1/services?countryCode=US`.
   - `BODY`: nguyên văn chuỗi JSON gửi trong body (đúng từng byte). Request không có body → chuỗi rỗng.
2. Tính `HMAC-SHA256(secret, chuỗi cần ký)`, mã hóa **hex chữ thường** (64 ký tự).

> Lưu ý: ký đúng chuỗi body sẽ gửi đi. Không ký một object rồi serialize lại lần nữa khi gửi — thứ tự khóa / khoảng trắng khác nhau sẽ ra chữ ký khác.

### 4.2 Ví dụ

```
secret          = test_secret_123
X-VA-Timestamp  = 1797483600000
X-VA-Nonce      = 3f1c2a9e-8b7d-4c6e-9a1f-2b3c4d5e6f70
METHOD          = POST
PATH            = /open/v1/ping
BODY            = {"hello":"world"}
```

Chuỗi cần ký:

```
1797483600000
3f1c2a9e-8b7d-4c6e-9a1f-2b3c4d5e6f70
POST
/open/v1/ping
{"hello":"world"}
```

Dùng `POST /ping` để kiểm tra chữ ký trước khi gọi API khác — sai chữ ký, API trả `SIGNATURE_INVALID` kèm `stringToSign` máy chủ đã dựng (chỉ với khóa thử) để đối chiếu.

### 4.3 Mã mẫu

**Node.js**

```js
const crypto = require('crypto');

async function callVietAn(method, path, payload) {
  const account = process.env.VA_ACCOUNT;
  const secret = process.env.VA_SECRET;
  const timestamp = Date.now().toString();
  const nonce = crypto.randomUUID();
  const body = payload === undefined ? '' : JSON.stringify(payload);
  const toSign = [timestamp, nonce, method, path, body].join('\n');
  const signature = crypto.createHmac('sha256', secret).update(toSign, 'utf8').digest('hex');

  const res = await fetch('https://api.vietanexpress.com.vn' + path, {
    method,
    headers: {
      'X-VA-Account': account,
      'X-VA-Timestamp': timestamp,
      'X-VA-Nonce': nonce,
      'X-VA-Signature': signature,
      ...(body ? { 'Content-Type': 'application/json; charset=utf-8' } : {})
    },
    body: body || undefined
  });
  return res.json();
}

// callVietAn('GET', '/open/v1/services?countryCode=US');
```

**PHP**

```php
function callVietAn(string $method, string $path, ?array $payload = null): array {
    $account   = getenv('VA_ACCOUNT');
    $secret    = getenv('VA_SECRET');
    $timestamp = (string) round(microtime(true) * 1000);
    $nonce     = bin2hex(random_bytes(16));
    $body      = $payload === null ? '' : json_encode($payload, JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES);
    $toSign    = implode("\n", [$timestamp, $nonce, $method, $path, $body]);
    $signature = hash_hmac('sha256', $toSign, $secret);

    $headers = [
        "X-VA-Account: $account",
        "X-VA-Timestamp: $timestamp",
        "X-VA-Nonce: $nonce",
        "X-VA-Signature: $signature",
    ];
    if ($body !== '') $headers[] = 'Content-Type: application/json; charset=utf-8';

    $ch = curl_init('https://api.vietanexpress.com.vn' . $path);
    curl_setopt_array($ch, [
        CURLOPT_CUSTOMREQUEST  => $method,
        CURLOPT_HTTPHEADER     => $headers,
        CURLOPT_POSTFIELDS     => $body !== '' ? $body : null,
        CURLOPT_RETURNTRANSFER => true,
    ]);
    $result = curl_exec($ch);
    curl_close($ch);
    return json_decode($result, true);
}
```

**C# (.NET 6+)**

```csharp
using System.Security.Cryptography;
using System.Text;

static async Task<string> CallVietAnAsync(HttpClient http, string method, string path, string? body)
{
    var account = Environment.GetEnvironmentVariable("VA_ACCOUNT")!;
    var secret = Environment.GetEnvironmentVariable("VA_SECRET")!;
    var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
    var nonce = Guid.NewGuid().ToString();
    var toSign = string.Join("\n", timestamp, nonce, method, path, body ?? "");
    using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
    var signature = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(toSign))).ToLowerInvariant();

    var req = new HttpRequestMessage(new HttpMethod(method), "https://api.vietanexpress.com.vn" + path);
    req.Headers.Add("X-VA-Account", account);
    req.Headers.Add("X-VA-Timestamp", timestamp);
    req.Headers.Add("X-VA-Nonce", nonce);
    req.Headers.Add("X-VA-Signature", signature);
    if (!string.IsNullOrEmpty(body))
        req.Content = new StringContent(body, Encoding.UTF8, "application/json");
    var res = await http.SendAsync(req);
    return await res.Content.ReadAsStringAsync();
}
```

**Python**

```python
import hashlib, hmac, json, os, time, uuid, requests

def call_vietan(method: str, path: str, payload=None):
    account = os.environ["VA_ACCOUNT"]
    secret = os.environ["VA_SECRET"]
    timestamp = str(int(time.time() * 1000))
    nonce = str(uuid.uuid4())
    body = "" if payload is None else json.dumps(payload, ensure_ascii=False, separators=(",", ":"))
    to_sign = "\n".join([timestamp, nonce, method, path, body])
    signature = hmac.new(secret.encode(), to_sign.encode("utf-8"), hashlib.sha256).hexdigest()
    headers = {
        "X-VA-Account": account,
        "X-VA-Timestamp": timestamp,
        "X-VA-Nonce": nonce,
        "X-VA-Signature": signature,
    }
    if body:
        headers["Content-Type"] = "application/json; charset=utf-8"
    r = requests.request(method, "https://api.vietanexpress.com.vn" + path,
                         headers=headers, data=body.encode("utf-8") if body else None)
    return r.json()
```

---

## 5. Quy ước chung

### 5.1 Cấu trúc response

Thành công:

```json
{
  "code": "SUCCESS",
  "message": "Thành công",
  "requestId": "01JF8Z6Q1R3T6M2X9V4K7N5B0C",
  "data": { }
}
```

Lỗi:

```json
{
  "code": "VALIDATION_ERROR",
  "message": "Dữ liệu không hợp lệ",
  "requestId": "01JF8Z7A2B3C4D5E6F7G8H9J0K",
  "errors": [
    { "field": "receiver.address1", "code": "TOO_LONG", "message": "Tối đa 30 ký tự" },
    { "field": "invoice.items[0].unitPrice", "code": "MUST_BE_POSITIVE", "message": "Đơn giá phải lớn hơn 0" }
  ]
}
```

| Trường | Kiểu | Mô tả |
|---|---|---|
| `code` | string | `SUCCESS` hoặc mã lỗi ở [mục 7](#7-mã-lỗi). **Hệ thống khách nên xử lý theo `code`**, không theo `message` |
| `message` | string | Câu mô tả tiếng Việt, để hiển thị / ghi log |
| `requestId` | string | Mã request — gửi kèm khi báo lỗi cho CS |
| `data` | object / array | Dữ liệu trả về (chỉ khi thành công) |
| `errors` | array | Chi tiết lỗi theo trường: `{ field, code, message, expected? }`. **Luôn có** với `VALIDATION_ERROR`; **có thể có** với mọi lỗi khác khi lỗi gắn với một trường cụ thể (ví dụ `CURRENCY_MISMATCH`, `POSTCODE_NOT_SERVED`, `REFERENCE_CONFLICT`). `field` là đường dẫn JSON, `expected` (nếu có) là giá trị đúng. Hệ thống khách nên đọc `errors` khi có, không phụ thuộc vào `code` |
| `warnings` | array | Cảnh báo không chặn tạo đơn (ví dụ kiện quá khổ bị hãng phụ thu) — cùng dạng `errors` |

Ví dụ lỗi nghiệp vụ có `errors`:

```json
{
  "code": "CURRENCY_MISMATCH",
  "message": "Hub Chuyên tuyến|Singapore chỉ nhận invoice bằng SGD",
  "requestId": "01JF8Z9C3D4E5F6G7H8J9K0L1M",
  "errors": [ { "field": "invoice.currency", "code": "INVALID_VALUE", "message": "Phải là SGD", "expected": "SGD" } ]
}
```

HTTP status đi kèm: `200` thành công · `400` sai dữ liệu · `401` sai xác thực / chữ ký · `403` không có quyền · `404` không tìm thấy · `409` xung đột trạng thái · `422` không thực hiện được theo nghiệp vụ · `429` vượt giới hạn tần suất · `5xx` lỗi máy chủ (thử lại sau).

### 5.2 Kiểu dữ liệu

| Loại | Quy ước |
|---|---|
| Ngày giờ | ISO 8601 có múi giờ, giờ Việt Nam: `2026-12-17T14:05:00+07:00` |
| Cân nặng | kg, số thập phân, tối đa 2 chữ số lẻ (`8.5`) |
| Kích thước | cm, số thập phân (`30.5`) |
| Tiền | Số thập phân, tối đa 2 chữ số lẻ, theo `invoice.currency` |
| Quốc gia | Mã ISO 3166-1 alpha-2 chữ in hoa (`US`, `SG`, `GB`) |
| Chuỗi | Độ dài tính theo **ký tự**. Không gửi ký tự điều khiển. Địa chỉ / tên người nhận nên viết **không dấu, chữ Latin** để hãng quốc tế in được |
| Trường không dùng | Bỏ hẳn khỏi JSON hoặc gửi `null` — không gửi chuỗi `"null"` |

### 5.3 Giới hạn tần suất

| Giới hạn | Mức |
|---|---|
| Mọi API / 1 tài khoản | 120 request / phút |
| Tạo nhiều vận đơn | 100 đơn / request |
| Lấy nhãn | 100 bill / request |
| Tra hành trình nhiều bill | 50 bill / request |
| Kích thước body | 2 MB |

Vượt mức → HTTP `429`, `code` = `RATE_LIMITED`, header `Retry-After` = số giây cần đợi.

### 5.4 Chống tạo trùng

`reference` là **duy nhất vĩnh viễn** trong tài khoản — kể cả đơn đã hủy. Một `reference` chỉ gắn với đúng một đơn.

| Tình huống | Kết quả |
|---|---|
| `reference` chưa có | Tạo đơn mới, `duplicated: false` |
| `reference` đã có, **cùng nội dung** (gửi lại sau timeout / lỗi mạng) | Không tạo đơn mới. HTTP `200`, trả lại đơn đã tạo với `duplicated: true` — kể cả khi đơn đó đã `CANCELLED` |
| `reference` đã có, **khác nội dung** | HTTP `409`, `code` = `REFERENCE_CONFLICT`, `errors[0].expected` = số bill / `id` của đơn đang giữ `reference` đó. Thường do gửi nhầm mã đơn |
| 2 request cùng `reference` đến **cùng lúc** | Máy chủ xử lý lần lượt: chỉ 1 đơn được tạo; request còn lại nhận chính đơn đó với `duplicated: true` (hoặc `409` nếu khác nội dung) |

"Cùng nội dung" = trùng các trường: `service`, `shipmentType`, `receiver.countryCode`, `receiver.postalCode`, `receiver.company`, `receiver.address1`, danh sách `packages` (số kiện, cân, kích thước) và tổng giá trị invoice. Khác ở trường khác (ví dụ email người nhận) vẫn coi là gửi lại.

**Gửi lại sau timeout:** giữ nguyên `reference` và body, nhưng tạo **`X-VA-Timestamp` và `X-VA-Nonce` mới rồi ký lại** — không gửi lại nguyên header cũ, vì nonce đã dùng sẽ bị từ chối (`NONCE_REUSED`).

**Tạo đơn thay thế cho đơn đã hủy:** dùng `reference` **mới** (ví dụ `SO-2026-000123-R1`). Gửi lại `reference` cũ luôn nhận về đơn đã hủy — nhờ vậy một lần gửi lại muộn không bao giờ vô tình tạo thêm đơn.

---

## 6. Danh sách API

### 6.1 Kiểm tra kết nối

`POST /ping` — kiểm tra khóa và chữ ký. Body tùy ý (JSON).

Response `data`:

```json
{ "account": "VA201008-TEST", "test": true, "customerName": "CONG TY TNHH ABC", "serverTime": "2026-12-17T14:05:00+07:00", "issueBillEnabled": true }
```

`issueBillEnabled` = `false`: tài khoản đang ở chế độ **chỉ lưu đơn chờ duyệt** — đơn tạo qua API có trạng thái `DRAFT`, CS Việt An kiểm tra và cấp bill (xem [6.5](#65-tạo-vận-đơn)).

---

### 6.2 Danh mục dịch vụ

`GET /services?countryCode=US`

| Tham số | Bắt buộc | Mô tả |
|---|---|---|
| `countryCode` | không | Lọc dịch vụ / hub phục vụ nước đến này. Bỏ trống → toàn bộ danh mục |

Response `data`:

```json
[
  {
    "carrier": "DHL",
    "hubs": [
      { "hub": "Singapore", "code": "DHL-SIN", "currency": null, "perPackageBill": false, "postalCodeRequired": false },
      { "hub": "Viet Nam", "code": "DHL-VN", "currency": null, "perPackageBill": false, "postalCodeRequired": false }
    ]
  },
  {
    "carrier": "Chuyên tuyến",
    "hubs": [
      { "hub": "AU_AuPost", "code": "CT-AUPOST", "currency": "AUD", "perPackageBill": true, "postalCodeRequired": true }
    ]
  }
]
```

| Trường | Mô tả |
|---|---|
| `carrier`, `hub` | Gửi **đúng nguyên văn** vào `service.carrier` / `service.hub` khi tạo đơn (không phân biệt hoa thường) |
| `code` | Mã dịch vụ in trên bill — chỉ để hiển thị |
| `currency` | Hub bắt buộc tiền tệ invoice này (`SGD`, `AUD`, `EUR`, `GBP`); `null` = tự chọn |
| `perPackageBill` | `true`: **mỗi kiện 1 bill** — đơn N kiện được cấp N số bill, mỗi dòng invoice phải ghi `packageNo` |
| `postalCodeRequired` | `true`: bắt buộc mã bưu chính và mã phải nằm trong vùng phục vụ của hub |

Danh mục có thể thay đổi (Việt An thêm / ngưng hub). Khuyến nghị lưu đệm tối đa **1 ngày**.

---

### 6.3 Danh mục quốc gia

`GET /countries`

```json
[
  { "code": "US", "name": "United States", "dialCode": "+1", "stateRequired": true, "eu": false },
  { "code": "DE", "name": "Germany", "dialCode": "+49", "stateRequired": false, "eu": true }
]
```

`stateRequired`: bắt buộc `receiver.state` (US, CA, AU). `eu`: nước EU — nhận `iossNo` / `eoriNo`.

---

### 6.4 Tra mã bưu chính

`GET /postal-codes?countryCode=AU&postalCode=2000&hub=AU_AuPost`

| Tham số | Bắt buộc | Mô tả |
|---|---|---|
| `countryCode` | có | Mã nước |
| `postalCode` | có | Mã bưu chính |
| `carrier`, `hub` | không | Có thì kiểm tra thêm hub có phục vụ mã này không |

```json
{
  "postalCode": "2000",
  "places": [ { "city": "Sydney", "state": "New South Wales", "stateCode": "NSW" } ],
  "remoteAreas": [ { "carrier": "Fedex", "tier": "Tier B" } ],
  "served": true
}
```

| Trường | Mô tả |
|---|---|
| `places` | Thành phố / bang dùng mã này (có thể nhiều nơi). Rỗng = không tra được — **vẫn được tạo đơn** trừ hub bắt buộc mã bưu chính |
| `remoteAreas` | Hãng xếp mã này vào vùng sâu vùng xa (có thể bị phụ phí). Rỗng = không thuộc |
| `served` | Chỉ có khi gửi `hub`: `false` = hub không giao tới mã này, tạo đơn sẽ lỗi `POSTCODE_NOT_SERVED` |

---

### 6.5 Tạo vận đơn

`POST /shipments`

Tạo 1 vận đơn. Mặc định đơn được **cấp số bill ngay** (`status` = `ISSUED`) và in nhãn được luôn. Nếu tài khoản ở chế độ chờ duyệt (`issueBillEnabled` = `false`), đơn lưu với `status` = `DRAFT`, chưa có số bill — CS Việt An cấp bill sau, khách theo dõi bằng [6.7](#67-xem-vận-đơn).

#### Request body

| Trường | Kiểu | Bắt buộc | Độ dài / giá trị | Mô tả |
|---|---|---|---|---|
| `reference` | string | có | ≤ 50 | Mã đơn của khách, duy nhất trong tài khoản (xem [5.4](#54-chống-tạo-trùng)). In trên bill (Ref no.) |
| `service` | object | có | | |
| `service.carrier` | string | có | | Hãng, theo [6.2](#62-danh-mục-dịch-vụ) |
| `service.hub` | string | có | | Hub, theo [6.2](#62-danh-mục-dịch-vụ) |
| `shipmentType` | string | có | `DOC` \| `PACK` | `DOC` chứng từ, `PACK` hàng hóa. `DOC` > 2 kg tự chuyển `PACK` (có cảnh báo) — khi đó cần đủ kích thước và invoice |
| `description` | string | có | ≤ 150 | Mô tả tổng quan hàng (tiếng Anh). `DOC` có thể ghi `Document` |
| `shipper` | object | không | | Người gửi. **Bỏ trống cả object → lấy theo hồ sơ khách tại Việt An** |
| `shipper.company` | string | khi có `shipper` | ≤ 250 | Tên công ty / người gửi |
| `shipper.contact` | string | khi có `shipper` | ≤ 100 | Người liên hệ |
| `shipper.phone` | string | khi có `shipper` | ≤ 50 | Điện thoại |
| `shipper.email` | string | không | ≤ 150 | |
| `shipper.address` | string | khi có `shipper` | ≤ 500 | Địa chỉ lấy hàng |
| `shipper.taxId` | string | không | | MST 10 số, `10số-3số`, CCCD 12 số, hoặc `NN-` + số hộ chiếu |
| `shipper.originalShipper` | string | không | ≤ 150 | Tên shipper gốc (chỉ khách forwarder) |
| `receiver` | object | có | | Người nhận |
| `receiver.countryCode` | string | có | ISO-2 | Nước đến |
| `receiver.company` | string | có | ≤ 250 | Tên công ty / người nhận |
| `receiver.contact` | string | có | ≤ 100 | Người liên hệ |
| `receiver.phone` | string | có | ≤ 50 | Điện thoại (có thể kèm mã nước `+1 …`) |
| `receiver.email` | string | không | ≤ 150 | |
| `receiver.taxId` | string | không | ≤ 100 | Tax ID / VAT người nhận |
| `receiver.iossNo` | string | không | `IM` + 10 số | Chỉ nước EU |
| `receiver.eoriNo` | string | không | 2 chữ + ≤ 15 ký tự | Chỉ nước EU |
| `receiver.postalCode` | string | tùy hub | ≤ 50 | Bắt buộc khi hub `postalCodeRequired` |
| `receiver.city` | string | có | ≤ 50 | Thành phố |
| `receiver.state` | string | khi nước `stateRequired` | ≤ 50 | Tỉnh / bang (US, CA, AU) |
| `receiver.address1` | string | có | ≤ 30 | Địa chỉ dòng 1 |
| `receiver.address2` | string | có | ≤ 30 | Địa chỉ dòng 2 |
| `receiver.address3` | string | không | ≤ 250 | Địa chỉ dòng 3 |
| `packages` | array | có | 1–50 dòng | Kiện hàng. Mỗi dòng = 1 nhóm kiện giống nhau |
| `packages[].quantity` | int | có | ≥ 1 | Số kiện của dòng |
| `packages[].weightKg` | number | có | > 0 | Cân thực **1 kiện** |
| `packages[].lengthCm` | number | `PACK` | > 0 | Dài 1 kiện |
| `packages[].widthCm` | number | `PACK` | > 0 | Rộng |
| `packages[].heightCm` | number | `PACK` | > 0 | Cao |
| `packages[].packageType` | string | không | xem [8.2](#82-loại-kiện-packagespackagetype) | Mặc định `CARTON` |
| `invoice` | object | `PACK` | | Invoice — **bắt buộc với hàng hóa**. `DOC` bỏ trống |
| `invoice.currency` | string | có | `USD` \| `SGD` \| `EUR` \| `GBP` \| `AUD` | Hub có `currency` thì phải đúng tiền tệ đó |
| `invoice.exportType` | string | có | `GIFT` \| `SAMPLE` \| `OTHER` | Hình thức xuất khẩu |
| `invoice.exportReason` | string | khi `OTHER` | ≤ 100 | Lý do xuất khẩu |
| `invoice.shippingFee` | number | không | ≥ 0 | Phí vận chuyển khai trên invoice |
| `invoice.items` | array | có | 1–50 dòng | Mặt hàng |
| `invoice.items[].descriptionEn` | string | có | ≤ 170 | Tên hàng tiếng Anh |
| `invoice.items[].descriptionVi` | string | không | ≤ 170 | Tên hàng tiếng Việt |
| `invoice.items[].manufacturer` | string | không | ≤ 300 | Nhà sản xuất |
| `invoice.items[].originCountry` | string | không | ISO-2 | Xuất xứ, mặc định `VN` |
| `invoice.items[].hsCode` | string | không | 6, 8 hoặc 10 chữ số | Mã HS |
| `invoice.items[].quantity` | number | có | > 0 | Số nguyên với `PCS`, `SETS`, `BOX`, `BAG`, `PAIRS`, `ROLLS` |
| `invoice.items[].unit` | string | không | ≤ 20 | Mặc định `PCS`, xem [8.3](#83-đơn-vị-tính-invoiceitemsunit) |
| `invoice.items[].unitPrice` | number | có | > 0, ≤ 2 số lẻ | Đơn giá |
| `invoice.items[].packageNo` | int | khi hub `perPackageBill` | 1..tổng số kiện | Mặt hàng thuộc kiện thứ mấy |

#### Ví dụ request

```json
{
  "reference": "SO-2026-000123",
  "service": { "carrier": "DHL", "hub": "Singapore" },
  "shipmentType": "PACK",
  "description": "Women's dresses",
  "receiver": {
    "countryCode": "US",
    "company": "ABC TRADING LLC",
    "contact": "John Smith",
    "phone": "+1 415 555 0100",
    "email": "john@abctrading.com",
    "postalCode": "94105",
    "city": "San Francisco",
    "state": "CA",
    "address1": "100 Market Street",
    "address2": "Suite 300",
    "address3": null
  },
  "packages": [
    { "quantity": 2, "weightKg": 3.2, "lengthCm": 40, "widthCm": 30, "heightCm": 20, "packageType": "CARTON" }
  ],
  "invoice": {
    "currency": "USD",
    "exportType": "SAMPLE",
    "shippingFee": 0,
    "items": [
      { "descriptionEn": "Women's cotton dress", "descriptionVi": "Váy cotton nữ", "manufacturer": "ABC Garment", "originCountry": "VN", "hsCode": "620442", "quantity": 10, "unit": "PCS", "unitPrice": 12.5 },
      { "descriptionEn": "Silk scarf", "quantity": 5, "unit": "PCS", "unitPrice": 8 }
    ]
  }
}
```

#### Response `data`

```json
{
  "id": 884512,
  "reference": "SO-2026-000123",
  "status": "ISSUED",
  "billCode": "6156980",
  "billCodes": ["6156980"],
  "duplicated": false,
  "service": { "carrier": "DHL", "hub": "Singapore" },
  "pieces": 2,
  "grossWeightKg": 6.4,
  "volumetricWeightKg": 10.0,
  "chargeableWeightKg": 10.0,
  "remoteArea": null,
  "trackingUrl": "https://portal.vietanexpress.com.vn/tracking/6156980",
  "createdAt": "2026-12-17T14:05:00+07:00"
}
```

Đơn ở chế độ chờ duyệt (`DRAFT`) — chưa có số bill, chưa in nhãn, chưa tra hành trình được:

```json
{
  "id": 884512,
  "reference": "SO-2026-000123",
  "status": "DRAFT",
  "billCode": null,
  "billCodes": [],
  "duplicated": false,
  "service": { "carrier": "DHL", "hub": "Singapore" },
  "pieces": 2,
  "grossWeightKg": 6.4,
  "volumetricWeightKg": 10.0,
  "chargeableWeightKg": 10.0,
  "remoteArea": null,
  "trackingUrl": null,
  "createdAt": "2026-12-17T14:05:00+07:00"
}
```

Theo dõi đơn `DRAFT`: gọi `GET /shipments?id=884512` (hoặc `?reference=`) **không dày hơn 15 phút / lần** cho tới khi `status` đổi sang `ISSUED` (có `billCode`, `billCodes`, `trackingUrl`) hoặc `CANCELLED` (CS từ chối / khách hủy).

`warnings` (ngang hàng `data`) có thể có, ví dụ:

```json
"warnings": [ { "field": "packages[0]", "code": "CARRIER_SURCHARGE", "message": "Kiện vượt mức hàng nặng / quá khổ của DHL — sẽ bị phụ thu phí của hãng" } ]
```

| Trường | Mô tả |
|---|---|
| `id` | Mã đơn trong hệ thống Việt An — dùng cho hủy đơn `DRAFT` |
| `status` | `ISSUED` đã cấp bill · `DRAFT` chờ CS duyệt |
| `billCode` | Số bill (bill đầu tiên nếu tách nhiều bill). `null` khi `DRAFT` |
| `billCodes` | Mọi số bill. Hub `perPackageBill`: N kiện → N bill, theo thứ tự kiện. `[]` khi `DRAFT` |
| `duplicated` | `true` = `reference` đã có, đây là đơn cũ (không tạo mới) |
| `grossWeightKg` | Tổng cân thực khách khai, **không làm tròn** (ví dụ: 3,2 kg × 2 kiện = 6,4 kg) |
| `volumetricWeightKg` | Tổng cân quy đổi **đã làm tròn từng kiện** theo quy tắc hãng ([8.4](#84-quy-tắc-cân-tính-cước)). Ví dụ: 40 × 30 × 20 / 5000 = 4,8 kg → lên 5 kg (bậc 0,5 kg), × 2 kiện = 10 kg |
| `chargeableWeightKg` | Cân tính cước tạm tính: mỗi kiện lấy `max(cân thực, cân quy đổi)` rồi làm tròn lên, nhân số kiện, cộng lại, rồi áp mốc tổng của hãng (nếu có). Ví dụ: max(3,2; 4,8) = 4,8 → 5 kg × 2 = **10 kg**. Kho Việt An cân lại khi nhận hàng |
| `remoteArea` | Ví dụ `"Fedex (Tier B)"` nếu địa chỉ thuộc vùng sâu vùng xa, `null` nếu không |
| `trackingUrl` | Trang tra cứu công khai — gửi cho người nhận. `null` khi `DRAFT` |

---

### 6.6 Tạo nhiều vận đơn

`POST /shipments/batch`

```json
{ "shipments": [ { "reference": "SO-1", "...": "giống body 6.5" }, { "reference": "SO-2", "...": "..." } ] }
```

- Tối đa **100 đơn** / request. `reference` không được trùng nhau trong cùng request.
- Xử lý **từng đơn độc lập**: đơn lỗi không làm hỏng đơn khác. HTTP `200` khi cả request đã qua xác thực, hạn mức (100 đơn, 2 MB, tần suất) và kiểm tra cấu trúc; lỗi ở từng đơn nằm trong `results[]` (`code` khác `SUCCESS`). Request sai xác thực / sai cấu trúc / vượt hạn mức thì trả lỗi HTTP như thường (`401`, `400`, `429`) và không xử lý đơn nào.

Response `data`:

```json
{
  "total": 2, "succeeded": 1, "failed": 1,
  "results": [
    { "index": 0, "reference": "SO-1", "code": "SUCCESS", "data": { "id": 884513, "status": "ISSUED", "billCode": "6156981", "billCodes": ["6156981"], "...": "giống 6.5" } },
    { "index": 1, "reference": "SO-2", "code": "VALIDATION_ERROR", "message": "Dữ liệu không hợp lệ", "errors": [ { "field": "receiver.city", "code": "REQUIRED", "message": "Bắt buộc" } ] }
  ]
}
```

---

### 6.7 Xem vận đơn

`GET /shipments/{billCode}` hoặc `GET /shipments?reference=SO-2026-000123` hoặc `GET /shipments?id=884512`

Trả lại toàn bộ dữ liệu đơn như lúc tạo (cùng cấu trúc body [6.5](#65-tạo-vận-đơn)) cộng thêm:

```json
{
  "id": 884512,
  "status": "ISSUED",
  "billCode": "6156980",
  "billCodes": ["6156980"],
  "trackingStatus": "IN_TRANSIT",
  "sentAt": "2026-12-18T09:30:00+07:00",
  "deliveredAt": null,
  "cancelledAt": null,
  "cancelRequest": { "status": "REJECTED", "requestNo": "TRB-1024", "requestedAt": "2026-12-17T15:00:00+07:00", "note": "Hàng đã lên xe đi sân bay" },
  "chargeableWeightKg": 10.0,
  "connectAwb": "1234567890",
  "...": "các trường như request 6.5"
}
```

| Trường | Mô tả |
|---|---|
| `status` | `DRAFT` · `ISSUED` · `CANCELLED` |
| `trackingStatus` | Trạng thái vận chuyển, xem [8.5](#85-trạng-thái-vận-chuyển-trackingstatus) |
| `cancelRequest` | Yêu cầu hủy gần nhất của đơn, `null` nếu chưa từng gửi. `status`: `PENDING` chờ CS · `REJECTED` CS từ chối (đơn vẫn đi, `note` ghi lý do) · `APPROVED` đã hủy (`status` đơn = `CANCELLED`). Bị từ chối thì khách có thể gửi yêu cầu hủy lại |
| `connectAwb` | Số bill của hãng chặng quốc tế (có sau khi Việt An khai thác hàng) |
| `chargeableWeightKg` | Sau khi kho cân lại thì là số kho cân |

Chỉ xem được đơn của chính tài khoản, trong **6 tháng** gần nhất.

---

### 6.8 Lấy nhãn và chứng từ in

`POST /labels`

| Trường | Kiểu | Bắt buộc | Mô tả |
|---|---|---|---|
| `billCodes` | string[] | có | 1–100 số bill đã cấp (`ISSUED`) |
| `types` | string[] | có | Một hoặc nhiều loại dưới đây |

| `types` | Chứng từ | Khổ giấy |
|---|---|---|
| `BILL_A4` | Vận đơn đầy đủ: 3 liên + điều khoản dịch vụ + shipping mark | A4 ngang |
| `BILL_A4_COPY23` | Vận đơn bỏ liên 1 (liên người gửi) và điều khoản — chỉ liên 2-3 + shipping mark | A4 ngang |
| `BILL_A4_COPY23_ONLY` | Chỉ liên 2-3, không shipping mark | A4 ngang |
| `LABEL_A6` | Nhãn dán kiện (shipping mark), **1 nhãn / kiện** | A6 105×148 mm (máy in nhiệt 100×150 dùng được); in trên A4 thì 2 nhãn / tờ |
| `INVOICE` | Commercial invoice, 3 bản / đơn (hub mỗi kiện 1 bill: 3 bản / kiện). Đơn `DOC` không có invoice | A4 dọc |
| `CVCK` | Công văn cam kết nội dung hàng xuất | A4 dọc |

Ví dụ:

```json
{ "billCodes": ["6156980", "6156981"], "types": ["LABEL_A6", "INVOICE"] }
```

Response `data`:

```json
{
  "url": "https://api.vietanexpress.com.vn/open/v1/labels/view/9f2c…e1",
  "expiresAt": "2026-12-17T14:35:00+07:00",
  "skipped": [ { "billCode": "6156981", "type": "INVOICE", "reason": "Đơn chứng từ không có invoice" } ]
}
```

- `url` là trang **HTML** in được ngay trên trình duyệt (tự mở hộp thoại in), **không cần chữ ký**, hết hạn sau **30 phút**. Gọi lại `POST /labels` để lấy link mới.
- Nhiều bill / nhiều loại: trang xếp **theo từng đơn** (đơn 1: vận đơn → nhãn → invoice → công văn, rồi tới đơn 2).
- Mã vạch / QR trên nhãn chứa số bill. Nhãn phải dán lên kiện trước khi giao hàng cho Việt An.

---

### 6.9 Tra hành trình

`GET /tracking/{billCode}` — 1 bill

`POST /tracking/batch` — nhiều bill, body `{ "billCodes": ["6156980", "6156981"] }` (≤ 50)

Response `data` của `GET /tracking/{billCode}`:

```json
{
  "billCode": "6156980",
  "reference": "SO-2026-000123",
  "trackingStatus": "IN_TRANSIT",
  "carrier": "DHL",
  "connectAwb": "1234567890",
  "destination": "United States",
  "sentAt": "2026-12-18T09:30:00+07:00",
  "estimatedDelivery": "2026-12-23",
  "delivered": null,
  "events": [
    { "time": "2026-12-19T06:40:00+07:00", "status": "IN_TRANSIT", "description": "Departed facility", "location": "Singapore" },
    { "time": "2026-12-18T09:30:00+07:00", "status": "IN_TRANSIT", "description": "Đã rời kho Việt An", "location": "Ho Chi Minh City" },
    { "time": "2026-12-17T14:05:00+07:00", "status": "CREATED", "description": "Đã tạo vận đơn", "location": null }
  ]
}
```

Response `data` của `POST /tracking/batch` — mảng `results`, **mỗi phần tử ứng với 1 `billCode` gửi lên, giữ đúng thứ tự gửi**; ghép kết quả theo trường `billCode` (bill gửi trùng chỉ trả 1 lần). HTTP `200` khi request hợp lệ, kể cả có bill không tìm thấy:

```json
{
  "results": [
    { "billCode": "6156980", "code": "SUCCESS", "data": { "billCode": "6156980", "trackingStatus": "IN_TRANSIT", "...": "giống response 1 bill" } },
    { "billCode": "6159999", "code": "NOT_FOUND", "message": "Không có bill này trong tài khoản" }
  ]
}
```

- `events` xếp **mới nhất trước**. `time` là giờ Việt Nam (đã quy đổi từ giờ địa phương của hãng).
- `delivered` khi đã giao: `{ "time": "2026-12-23T14:20:00-08:00", "signer": "J SMITH" }`.
- Bill không thuộc tài khoản hoặc không tồn tại → `GET` trả `404 NOT_FOUND`; batch trả phần tử `code` = `NOT_FOUND` như ví dụ trên.
- Đơn `DRAFT` chưa có bill nên không tra được; đơn đã hủy trả `trackingStatus` = `CANCELLED`.
- Hành trình chặng hãng được cập nhật định kỳ; không nên gọi lại cùng 1 bill dưới **30 phút**.

---

### 6.10 Hủy vận đơn

`POST /shipments/{billCode}/cancel` — đơn đã cấp bill

`POST /shipments/draft/{id}/cancel` — đơn `DRAFT` (chưa có bill)

**Hủy là hủy cả đơn.** Đơn hub mỗi kiện 1 bill (nhiều `billCodes`): gửi bất kỳ `billCode` nào của đơn cũng hủy **toàn bộ** các bill của đơn đó — không hủy lẻ từng kiện. Muốn bớt kiện: hủy cả đơn rồi tạo đơn mới với `reference` mới.

Body:

```json
{ "reason": "Khách đổi địa chỉ, tạo lại đơn mới" }
```

| Trường | Bắt buộc | Mô tả |
|---|---|---|
| `reason` | có | Lý do, ≤ 500 ký tự |

Kết quả theo trạng thái đơn:

| Trạng thái đơn | Kết quả | `data.result` |
|---|---|---|
| `DRAFT` | Hủy ngay. Đơn **vẫn tra được** bằng `GET /shipments?id=` / `?reference=` với `status` = `CANCELLED` (không trả 404) | `CANCELLED` |
| `ISSUED`, Việt An **chưa nhận hàng** | Tạo **yêu cầu hủy** gửi CS. CS xác nhận thì đơn chuyển `CANCELLED` (xem bằng [6.7](#67-xem-vận-đơn)); CS từ chối (ví dụ hàng đã lên xe) thì đơn giữ `ISSUED`, `cancelRequest.status` = `REJECTED` kèm lý do. Theo dõi kết quả bằng [6.7](#67-xem-vận-đơn), không dày hơn 15 phút / lần | `CANCEL_REQUESTED` |
| Đã nhận hàng / đang vận chuyển / đã giao | Không hủy được qua API — `409 ALREADY_SHIPPED`, liên hệ CS | — |
| Đã có yêu cầu hủy đang chờ (`cancelRequest.status` = `PENDING`) | `409 CANCEL_PENDING` | — |
| Đơn đã `CANCELLED` | `409 ALREADY_CANCELLED` | — |

`reference` của đơn đã hủy **không dùng lại được** (xem [5.4](#54-chống-tạo-trùng)).

```json
{ "id": 884512, "billCodes": ["6156980"], "result": "CANCEL_REQUESTED", "requestNo": "TRB-1024" }
```

`billCodes` = mọi bill của đơn bị ảnh hưởng (đơn `DRAFT`: `[]`).

---

### 6.11 Giả lập hành trình (chỉ khóa thử)

`POST /sandbox/shipments/{billCode}/events` — đổi trạng thái đơn thử để kiểm thử luồng tra hành trình / hủy đơn.

```json
{ "status": "IN_TRANSIT", "description": "Departed facility", "location": "Singapore" }
```

`status`: `RECEIVED` · `IN_TRANSIT` · `DELIVERED` · `CANCELLED` (giả lập CS xác nhận hủy) · `CANCEL_REJECTED` (giả lập CS từ chối yêu cầu hủy, `description` = lý do). Gọi bằng khóa thật → `404`.

---

## 7. Mã lỗi

| `code` | HTTP | Nghĩa / cách xử lý |
|---|---|---|
| `SUCCESS` | 200 | Thành công |
| `VALIDATION_ERROR` | 400 | Sai dữ liệu — xem `errors[]` |
| `INVALID_JSON` | 400 | Body không phải JSON hợp lệ / sai UTF-8 |
| `ACCOUNT_INVALID` | 401 | `X-VA-Account` không tồn tại hoặc đã bị thu hồi |
| `SIGNATURE_INVALID` | 401 | Sai chữ ký — kiểm tra chuỗi cần ký ([4.1](#41-cách-tính-chữ-ký)) |
| `TIMESTAMP_EXPIRED` | 401 | Giờ máy gửi lệch quá 5 phút — đồng bộ giờ (NTP) |
| `NONCE_REUSED` | 401 | `X-VA-Nonce` đã dùng — mỗi request một nonce mới |
| `IP_NOT_ALLOWED` | 403 | IP không nằm trong danh sách đã đăng ký |
| `API_DISABLED` | 403 | Tài khoản đang bị tạm khóa API — liên hệ CS |
| `NOT_FOUND` | 404 | Không có bill / đơn, hoặc không thuộc tài khoản |
| `DUPLICATE_IN_BATCH` | 400 | 2 đơn trong cùng batch trùng `reference` |
| `SERVICE_NOT_FOUND` | 422 | `carrier` / `hub` không có trong danh mục |
| `SERVICE_NOT_AVAILABLE` | 422 | Hub không phục vụ nước đến này |
| `POSTCODE_NOT_SERVED` | 422 | Hub không giao tới mã bưu chính này |
| `CURRENCY_MISMATCH` | 422 | Hub bắt buộc tiền tệ khác — `errors[0].expected` là tiền tệ đúng |
| `REFERENCE_CONFLICT` | 409 | `reference` đã dùng cho một đơn khác nội dung — `errors[0].expected` là bill / `id` đơn đó ([5.4](#54-chống-tạo-trùng)) |
| `INVOICE_REQUIRED` | 422 | Hàng hóa chưa khai invoice / dòng hàng thiếu thông tin / đơn giá = 0 |
| `PACKAGE_NO_REQUIRED` | 422 | Hub mỗi kiện 1 bill: dòng invoice thiếu `packageNo`, hoặc có kiện không có mặt hàng nào |
| `SHIPPER_PROFILE_INCOMPLETE` | 422 | Không gửi `shipper` mà hồ sơ khách tại Việt An thiếu tên / điện thoại / địa chỉ |
| `ALREADY_SHIPPED` | 409 | Đơn đã nhận hàng / đang đi — không hủy được |
| `CANCEL_PENDING` | 409 | Đơn đã có yêu cầu hủy đang chờ CS |
| `ALREADY_CANCELLED` | 409 | Đơn đã hủy |
| `NOT_ISSUED` | 409 | Lấy nhãn cho đơn chưa cấp bill (`DRAFT`) |
| `RATE_LIMITED` | 429 | Vượt giới hạn — đợi `Retry-After` giây |
| `PAYLOAD_TOO_LARGE` | 413 | Body > 2 MB |
| `INTERNAL_ERROR` | 500 | Lỗi máy chủ — thử lại, báo CS kèm `requestId` nếu lặp lại |
| `SERVICE_UNAVAILABLE` | 503 | Đang bảo trì — thử lại sau |

Mã lỗi từng trường (`errors[].code`): `REQUIRED` · `TOO_LONG` · `INVALID_FORMAT` · `INVALID_VALUE` · `MUST_BE_POSITIVE` · `NOT_ALLOWED` (trường không áp dụng, ví dụ `iossNo` ngoài EU).

---

## 8. Phụ lục

### 8.1 Hình thức xuất khẩu (`invoice.exportType`)

| Giá trị | Nghĩa |
|---|---|
| `GIFT` | Quà tặng, không giá trị thương mại |
| `SAMPLE` | Hàng mẫu |
| `OTHER` | Khác — ghi lý do ở `exportReason` |

### 8.2 Loại kiện (`packages[].packageType`)

| Giá trị | Nghĩa |
|---|---|
| `CARTON` | Thùng carton (mặc định) |
| `BAG` | Bao / túi |
| `PALLET` | Pallet |
| `WOODEN_CASE` | Kiện gỗ |

### 8.3 Đơn vị tính (`invoice.items[].unit`)

`PCS` (mặc định) · `SETS` · `BOX` · `BAG` · `PAIRS` · `ROLLS`. Đơn vị khác: ghi chữ tự do ≤ 20 ký tự (ví dụ `KG`, `M`) — khi đó `quantity` được phép có số lẻ.

### 8.4 Quy tắc cân tính cước

- Cân quy đổi 1 kiện = `Dài × Rộng × Cao (cm) / 5000`.
- Cân tính cước 1 kiện = `max(cân thực, cân quy đổi)`.
- **Mọi dịch vụ trừ Ecommerce:** kích thước làm tròn lên 0,5 cm (30,2 → 30,5); mỗi kiện lấy `max(cân thực, cân quy đổi)` làm tròn **lên** bậc 0,5 kg rồi nhân số kiện (1,2 kg → 1,5 kg; 3 kiện → 4,5 kg). UPS Expedited làm tròn lên bậc 1 kg.
- **Mốc tổng:** DHL tổng trên 30 kg, FedEx tổng trên 20,5 kg (FedEx FICP trên 32,5 kg) thì tổng làm tròn lên bậc 1 kg.
- Ví dụ (DHL, 2 kiện 40 × 30 × 20 cm, mỗi kiện 3,2 kg): quy đổi 4,8 kg → 5 kg / kiện; cân tính cước max(3,2; 4,8) → 5 kg × 2 = **10 kg**; `grossWeightKg` = 6,4, `volumetricWeightKg` = 10, `chargeableWeightKg` = 10.
- **Ecommerce:** không làm tròn kích thước; cân từng kiện làm tròn lên bậc 0,05 kg khi dưới 1 kg (0,21 → 0,25), bậc 0,1 kg từ 1 kg (1,11 → 1,2).
- Số cân trả về lúc tạo đơn là **tạm tính**; cân chính thức theo kho Việt An khi nhận hàng.

### 8.5 Trạng thái vận chuyển (`trackingStatus`)

| Giá trị | Nghĩa |
|---|---|
| `DRAFT` | Đơn chờ CS duyệt, chưa có bill |
| `CREATED` | Đã cấp bill, Việt An chưa nhận hàng |
| `RECEIVED` | Kho Việt An đã nhận hàng |
| `IN_TRANSIT` | Đã rời kho, đang vận chuyển |
| `DELIVERED` | Đã giao |
| `CANCEL_REQUESTED` | Đã gửi yêu cầu hủy, chờ CS |
| `CANCELLED` | Đã hủy |

### 8.6 Hub mỗi kiện 1 bill

Một số tuyến (ví dụ Chuyên tuyến Úc AuPost, EU, Canada, UK — xem `perPackageBill` ở [6.2](#62-danh-mục-dịch-vụ)) yêu cầu **mỗi kiện một bill và một invoice riêng**:

- Đơn có tổng N kiện được cấp N số bill (`billCodes`), bill thứ k ứng với kiện thứ k.
- Mỗi dòng `invoice.items` phải có `packageNo` (1..N); mỗi kiện phải có ít nhất 1 mặt hàng.
- Nhãn, invoice và hành trình đi theo từng bill.

### 8.7 Danh sách kiểm thử trước khi chạy thật

Chạy bằng **khóa thử**, gửi danh sách số bill thử / `requestId` cho CS nghiệm thu:

1. `POST /ping` thành công; cố ý sai `secret` → `SIGNATURE_INVALID`; gửi lại cùng nonce → `NONCE_REUSED`.
2. Lấy danh mục dịch vụ, quốc gia; tra 1 mã bưu chính.
3. Tạo 1 đơn `PACK` nhiều dòng kiện, nhiều mặt hàng → `ISSUED`.
4. Tạo 1 đơn `DOC`.
5. Gửi lại body bước 3 (nonce / chữ ký mới) → `duplicated: true`, cùng `billCode`; đổi `receiver.address1` mà giữ `reference` → `409 REFERENCE_CONFLICT`.
6. Tạo 1 đơn hub mỗi kiện 1 bill (2 kiện) → 2 `billCodes`.
7. Đơn sai dữ liệu (thiếu thành phố, địa chỉ > 30 ký tự) → xử lý được `VALIDATION_ERROR`.
8. Batch 3 đơn trong đó 1 đơn lỗi → 2 thành công, 1 lỗi.
9. Lấy nhãn `LABEL_A6`, `BILL_A4`, `INVOICE`; in thử trên máy in thực tế.
10. Giả lập `IN_TRANSIT`, `DELIVERED` ([6.11](#611-giả-lập-hành-trình-chỉ-khóa-thử)) → tra hành trình thấy đúng.
11. Hủy 1 đơn → `CANCEL_REQUESTED`, giả lập `CANCELLED` → xem đơn thấy `CANCELLED`; giả lập `CANCEL_REJECTED` → `cancelRequest.status` = `REJECTED`; đơn hub mỗi kiện 1 bill hủy bằng bill thứ 2 → cả 2 bill `CANCELLED`.
12. Tra hành trình batch gồm 1 bill đúng và 1 bill không có → ghép đúng kết quả theo `billCode`.
13. Xử lý `429 RATE_LIMITED` (đợi `Retry-After`).

---

## 9. Câu hỏi thường gặp

**Tạo đơn xong có cần làm gì trên portal không?** Không. Đơn tạo qua API hiện ngay trong "Đơn hàng của tôi" trên portal Việt An; khách vẫn xem / in / tra cứu được ở đó.

**Có sửa đơn được không?** Bản v1 chưa có API sửa. Đơn sai: hủy ([6.10](#610-hủy-vận-đơn)) rồi tạo lại, hoặc liên hệ CS sửa.

**Timeout khi tạo đơn thì sao?** Gửi lại cùng `reference` và cùng body, với timestamp / nonce / chữ ký **mới**. Đơn đã tạo thì nhận lại với `duplicated: true` — không bị tạo 2 lần ([5.4](#54-chống-tạo-trùng)).

**Có báo giá cước qua API không?** Chưa có ở v1 (dự kiến v2).

**Có webhook báo trạng thái không?** Chưa có ở v1 (dự kiến v2). Hiện tra định kỳ bằng `POST /tracking/batch`, không dưới 30 phút / bill.

**Người gửi trên bill là ai?** Mặc định theo hồ sơ khách tại Việt An. Gửi `shipper` để ghi người gửi khác (ví dụ từng shop của sàn).

**Vì sao địa chỉ người nhận tối đa 30 ký tự / dòng?** Giới hạn in nhãn của các hãng quốc tế. Địa chỉ dài: tách sang `address2`, `address3`.

---

## 10. Lịch sử thay đổi

| Phiên bản | Ngày | Nội dung |
|---|---|---|
| 1.0 (dự thảo) | 17/12/2026 | Bản đầu: xác thực chữ ký, danh mục, tạo đơn / batch, nhãn, hành trình, hủy, khóa thử (sandbox) |
| 1.0 (dự thảo) | 17/12/2026 | Sửa sau rà soát: gửi lại sau timeout (nonce mới), `REFERENCE_CONFLICT`, `reference` không dùng lại sau hủy, `cancelRequest`, theo dõi đơn chờ duyệt 15 phút, response `DRAFT`, hủy cả đơn nhiều bill, ví dụ cân 10 kg, `errors` ở lỗi nghiệp vụ, ví dụ tracking batch |
