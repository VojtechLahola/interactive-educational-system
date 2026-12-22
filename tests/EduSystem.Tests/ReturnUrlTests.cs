using EduSystem.Web.Components.Account;

namespace EduSystem.Tests;

public class ReturnUrlTests
{
    [Theory]
    [InlineData("/statistics", "/statistics")]
    [InlineData("/learn/csharp/loops/for-loop", "/learn/csharp/loops/for-loop")]
    [InlineData("/", "/")]
    [InlineData(null, "/learn")]
    [InlineData("", "/learn")]
    [InlineData("https://example.com", "/learn")]
    [InlineData("//example.com", "/learn")]
    [InlineData("/\\example.com", "/learn")]
    [InlineData("/\t/example.com", "/learn")]
    public void Keeps_only_addresses_inside_the_app(string? url, string expected) =>
        Assert.Equal(expected, ReturnUrl.Sanitize(url));
}
