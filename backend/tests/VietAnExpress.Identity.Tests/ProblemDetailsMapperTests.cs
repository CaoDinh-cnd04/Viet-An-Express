using Microsoft.AspNetCore.Http;
using VietAnExpress.SharedKernel.Web;
using Xunit;

namespace VietAnExpress.Identity.Tests;

/// <summary>Kiểm thử tấn công 11/11/2026: request quá lớn / hỏng trả đúng mã, không phải 500 "lỗi hệ thống".</summary>
public class ProblemDetailsMapperTests
{
    [Fact]
    public void Body_qua_lon_tra_413_khong_phai_500()
    {
        var http = new DefaultHttpContext();
        var tooLarge = ProblemDetailsMapper.FromException(http, new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge));
        Assert.Equal((413, "PAYLOAD_TOO_LARGE", "Dữ liệu quá lớn"), (tooLarge.Status, tooLarge.Extensions["error"], tooLarge.Title));

        var bad = ProblemDetailsMapper.FromException(http, new BadHttpRequestException("Malformed"));
        Assert.Equal(400, bad.Status);

        Assert.Equal(500, ProblemDetailsMapper.FromException(http, new InvalidOperationException("x")).Status);
    }
}
