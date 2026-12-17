using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using VietAnExpress.SharedKernel.Application;

namespace VietAnExpress.Identity.Shared;

/// <summary>
/// Email mã OTP đăng nhập portal (nhân viên Việt An + khách): tên Việt An Express, lời chào, mã chữ to đậm trong khung nền xanh nhạt,
/// thời hạn + lời nhắc không chia sẻ mã, lý do nhận email, chân thông tin công ty. Kèm bản chữ thuần (mã nằm riêng 1 dòng).
/// 15/12/2026: máy chủ email (pro43.emailserver.vn) giữ lại thư có mã trong tiêu đề → tiêu đề không có mã; bỏ logo nhúng và dòng xem trước ẩn —
/// mẫu này đã gửi thử qua support@ tới Gmail được. Bảng + style inline để Gmail / Outlook / điện thoại hiển thị giống nhau. Hàm thuần — có test.
/// </summary>
internal static class OtpEmail
{
    private const string Brand = "#0b4d39";
    private const string Text = "#1f2933";
    private const string Muted = "#6b7280";
    private const string Border = "#e5e7eb";
    private const string Font = "Arial,Helvetica,sans-serif";

    /// <param name="securityNote">Câu dặn khi không phải người nhận đang đăng nhập (khách / nhân viên khác nhau).</param>
    public static EmailMessage Build(string to, string name, string code, TimeSpan lifetime, string securityNote, EmailCompany company)
    {
        var minutes = lifetime.TotalMinutes.ToString(CultureInfo.InvariantCulture);
        return new EmailMessage(
            "Mã đăng nhập portal Việt An",
            PlainText(name, code, minutes, securityNote, company),
            To: [to],
            HtmlBody: Html(name, code, minutes, securityNote, company));
    }

    public static string Html(string name, string code, string minutes, string securityNote, EmailCompany company)
    {
        var footer = string.Join(" · ", FooterLines(company).Select(E));
        return $"""
            <!doctype html>
            <html lang="vi">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width,initial-scale=1">
            <title>Mã đăng nhập portal Việt An</title>
            </head>
            <body style="margin:0;padding:0;background:#ffffff;">
            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0"><tr><td align="center" style="padding:28px 16px;">
            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="max-width:520px;font-family:{Font};color:{Text};">
            <tr><td style="padding:0 0 18px;font-size:17px;font-weight:bold;color:{Brand};">Việt An Express</td></tr>
            <tr><td style="padding:0 0 14px;font-size:15px;line-height:1.6;">Xin chào <strong>{E(name)}</strong>,<br>mã đăng nhập portal Việt An Express của bạn là:</td></tr>
            <tr><td align="center" style="padding:18px 0;background:#eef6f2;border:1px solid #cfe5da;border-radius:6px;">
            <span style="font-family:Consolas,'Courier New',monospace;font-size:34px;font-weight:bold;letter-spacing:8px;color:{Brand};">{E(code)}</span></td></tr>
            <tr><td style="padding:14px 0 0;font-size:14px;line-height:1.6;">Hiệu lực <strong>{E(minutes)} phút</strong>, chỉ dùng một lần.<br>Không chia sẻ mã này với bất kỳ ai. Việt An không bao giờ hỏi mã qua điện thoại hoặc email.</td></tr>
            <tr><td style="padding:14px 0 0;font-size:13px;line-height:1.6;color:{Muted};">Bạn nhận được email này vì có yêu cầu đăng nhập portal Việt An Express bằng tài khoản của bạn. {E(securityNote)}</td></tr>
            <tr><td style="padding:18px 0 0;"><div style="border-top:1px solid {Border};"></div></td></tr>
            <tr><td style="padding:12px 0 0;font-size:12px;line-height:1.6;color:{Muted};">{footer}</td></tr>
            </table>
            </td></tr></table>
            </body>
            </html>
            """;
    }

    public static string PlainText(string name, string code, string minutes, string securityNote, EmailCompany company)
    {
        var t = new StringBuilder();
        t.Append("Xin chào ").Append(name).Append(",\n\n");
        t.Append("Mã đăng nhập portal Việt An Express của bạn:\n\n");
        t.Append("        ").Append(code).Append("\n\n");
        t.Append("Hiệu lực ").Append(minutes).Append(" phút, chỉ dùng một lần.\n");
        t.Append("Không chia sẻ mã này với bất kỳ ai. Việt An không bao giờ hỏi mã qua điện thoại hoặc email.\n\n");
        t.Append("Bạn nhận được email này vì có yêu cầu đăng nhập portal Việt An Express bằng tài khoản của bạn. ").Append(securityNote).Append("\n\n--\n");
        foreach (var line in FooterLines(company)) t.Append(line).Append('\n');
        return t.ToString();
    }

    private static IEnumerable<string> FooterLines(EmailCompany c) =>
        new[] { c.Name, c.Address, c.Hotline is { } hotline ? $"Hotline: {hotline}" : null, c.Website }.OfType<string>();

    private static readonly HtmlEncoder Encoder = HtmlEncoder.Create(UnicodeRanges.All);

    private static string E(string value) => Encoder.Encode(value);
}
