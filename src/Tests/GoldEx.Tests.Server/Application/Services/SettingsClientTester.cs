using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GoldEx.Client.Services;
using GoldEx.Sdk.Common.Data;
using GoldEx.Sdk.Common.Definitions;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace GoldEx.Tests.Server.Application.Services;

[TestFixture]
public class SettingsClientTester
{
    [Test]
    public async Task SmsHistory_ForwardsPagingSearchAndSortToServer()
    {
        using var handler = new CaptureHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://example.invalid") };
        using var services = new ServiceCollection()
            .AddClientServices()
            .AddSingleton(client)
            .AddSingleton(JsonSerializerOptions.Web)
            .BuildServiceProvider();
        using var scope = services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ISmsLogService>();
        var filter = new RequestFilter(20, 10, "پیام + 12", "CreatedAt", SortDirection.Descending);

        var page = await service.GetListAsync(filter);

        var query = QueryHelpers.ParseQuery(handler.RequestUri!.Query);
        Assert.Multiple(() =>
        {
            Assert.That(query["Skip"].ToString(), Is.EqualTo("20"));
            Assert.That(query["Take"].ToString(), Is.EqualTo("10"));
            Assert.That(query["Search"].ToString(), Is.EqualTo(filter.Search));
            Assert.That(query["SortLabel"].ToString(), Is.EqualTo(filter.SortLabel));
            Assert.That(query["SortDirection"].ToString(), Is.EqualTo("Descending"));
            Assert.That(page.Total, Is.EqualTo(24));
        });
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { total = 24, skip = 20, take = 10, data = Array.Empty<object>() })
            });
        }
    }
}
