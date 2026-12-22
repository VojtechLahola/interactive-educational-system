using EduSystem.Web.Components.Account;

namespace EduSystem.Tests;

public class ReturnUrlTests
{
    [Theory]
    [InlineData("/statistics", "/statistics")]
    [InlineData("/learn/csharp/loops/for-loop", "/learn/csharp/loops/for-loop")]
    [InlineData("/", "/")]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("https://example.com", "/")]
    [InlineData("//example.com", "/")]
    [InlineData("/\\example.com", "/")]
    [InlineData("/\t/example.com", "/")]
    public void Keeps_only_addresses_inside_the_app(string? url, string expected) =>
        Assert.Equal(expected, ReturnUrl.Sanitize(url));
}
