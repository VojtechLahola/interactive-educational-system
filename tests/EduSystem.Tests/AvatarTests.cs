using System.Net;
using EduSystem.Web.Components.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EduSystem.Tests;

public class AvatarTests
{
    [Theory]
    [InlineData("Jana", "J")]
    [InlineData("jana marie nováková", "JN")]
    [InlineData("😀 Novák", "😀N")]
    [InlineData("", "?")]
    public async Task Shows_the_first_letters_of_the_name(string name, string expected)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?> { ["Name"] = name });
            return (await renderer.RenderComponentAsync<Avatar>(parameters)).ToHtmlString();
        });

        Assert.Contains($">{expected}</span>", WebUtility.HtmlDecode(html));
    }
}
