using Microsoft.Extensions.Options;
using VietAnExpress.Shipments.OpenApi;
using VietAnExpress.Shipments.Printing;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

public class OpenApiLabelTokenTests
{
    private static readonly OpenApiSecrets Secrets = new(Options.Create(new OpenApiOptions { SecretKey = Convert.ToBase64String(new byte[32]) }));
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 7, 0, 0, TimeSpan.Zero);

    private static OpenApiLabelTicket Ticket(long expires) =>
        new(2, 290774, "VA290774", false, ["6194121"], [PrintDocs.LabelA6], expires);

    [Fact]
    public void Token_doc_lai_dung_noi_dung()
    {
        var token = OpenApiLabelToken.Create(Secrets, Ticket(Now.AddMinutes(30).ToUnixTimeSeconds()));
        var read = OpenApiLabelToken.Read(Secrets, token, Now);
        Assert.NotNull(read);
        Assert.Equal(290774, read!.CustomerId);
        Assert.Equal(["6194121"], read.Bills);
    }

    [Fact]
    public void Token_het_han_hoac_bi_sua_bi_tu_choi()
    {
        Assert.Null(OpenApiLabelToken.Read(Secrets, OpenApiLabelToken.Create(Secrets, Ticket(Now.AddSeconds(-1).ToUnixTimeSeconds())), Now));
        var token = OpenApiLabelToken.Create(Secrets, Ticket(Now.AddMinutes(30).ToUnixTimeSeconds()));
        // Đổi khách trong phần nội dung mà giữ chữ ký cũ → sai chữ ký.
        var forged = OpenApiLabelToken.Create(Secrets, Ticket(Now.AddMinutes(30).ToUnixTimeSeconds()) with { CustomerId = 1 }).Split('.')[0] + "." + token.Split('.')[1];
        Assert.Null(OpenApiLabelToken.Read(Secrets, forged, Now));
        Assert.Null(OpenApiLabelToken.Read(Secrets, "abc.def", Now));
        Assert.Null(OpenApiLabelToken.Read(Secrets, null, Now));
    }

    [Theory]
    [InlineData("6194121", true)]
    [InlineData("T0000012", true)]
    [InlineData("T0000012-2", true)]
    [InlineData("X0000012", false)]
    [InlineData("6194121-1", false)]
    [InlineData("", false)]
    public void So_bill_in_duoc(string bill, bool ok) => Assert.Equal(ok, BillA4.PrintableBill(bill));
}
