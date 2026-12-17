import { OPEN_API_URL } from '../api';

// Mẫu gọi GET /open/v1/services có ký HMAC-SHA256: chuỗi ký = timestamp \n nonce \n METHOD \n path \n body (tài liệu mục 4).
export type SampleLang = 'cURL' | 'Node.js' | 'C#' | 'PHP';
const url = () => OPEN_API_URL + '/services';
const path = () => new URL(url()).pathname;

export const samples: Record<SampleLang, (account: string) => string> = {
  cURL: account => `# Gọi thử danh mục dịch vụ — secret xem ở trang Khóa API
ACCOUNT="${account}"; SECRET="<secret key>"
TS=$(date +%s000); NONCE=$(uuidgen)
SIG=$(printf '%s\\n%s\\n%s\\n%s\\n%s' "$TS" "$NONCE" GET ${path()} "" \\
  | openssl dgst -sha256 -hmac "$SECRET" | sed 's/^.* //')
curl ${url()} \\
  -H "X-VA-Account: $ACCOUNT" -H "X-VA-Timestamp: $TS" \\
  -H "X-VA-Nonce: $NONCE" -H "X-VA-Signature: $SIG"`,

  'Node.js': account => `import crypto from 'node:crypto';

const account = '${account}', secret = process.env.VA_SECRET;
const ts = Date.now().toString(), nonce = crypto.randomUUID();
const path = '${path()}', body = '';
const sig = crypto.createHmac('sha256', secret)
  .update([ts, nonce, 'GET', path, body].join('\\n')).digest('hex');

const res = await fetch('${url()}', { headers: {
  'X-VA-Account': account, 'X-VA-Timestamp': ts,
  'X-VA-Nonce': nonce, 'X-VA-Signature': sig } });
console.log(await res.json());`,

  'C#': account => `using System.Security.Cryptography;
using System.Text;

var secret = Environment.GetEnvironmentVariable("VA_SECRET")!;
var ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
var nonce = Guid.NewGuid().ToString();
var toSign = $"{ts}\\n{nonce}\\nGET\\n${path()}\\n";
var sig = Convert.ToHexStringLower(
    HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(toSign)));

using var http = new HttpClient();
var req = new HttpRequestMessage(HttpMethod.Get, "${url()}");
req.Headers.Add("X-VA-Account", "${account}");
req.Headers.Add("X-VA-Timestamp", ts);
req.Headers.Add("X-VA-Nonce", nonce);
req.Headers.Add("X-VA-Signature", sig);
Console.WriteLine(await (await http.SendAsync(req)).Content.ReadAsStringAsync());`,

  PHP: account => `<?php
$secret = getenv('VA_SECRET');
$ts = (string) round(microtime(true) * 1000);
$nonce = bin2hex(random_bytes(16));
$sig = hash_hmac('sha256', "$ts\\n$nonce\\nGET\\n${path()}\\n", $secret);

$ch = curl_init('${url()}');
curl_setopt_array($ch, [CURLOPT_RETURNTRANSFER => true, CURLOPT_HTTPHEADER => [
  'X-VA-Account: ${account}', "X-VA-Timestamp: $ts",
  "X-VA-Nonce: $nonce", "X-VA-Signature: $sig"]]);
echo curl_exec($ch);`
};
