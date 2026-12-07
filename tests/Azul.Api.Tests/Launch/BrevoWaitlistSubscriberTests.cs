using System.Net;
using System.Text.Json;
using Azul.Api.Common.Exceptions;
using Azul.Api.Services.Waitlist;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Azul.Api.Tests.Launch;

// The call to Brevo, without the network: a fake handler answers and keeps the request.
public class BrevoWaitlistSubscriberTests
{
    [Fact]
    public async Task Posts_the_contact_to_the_list_with_update_enabled()
    {
        var handler = new RecordingHandler(HttpStatusCode.Created);

        await Subscriber(handler).SubscribeAsync("ana@test.com");

        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("https://api.brevo.com/v3/contacts", handler.Uri?.ToString());
        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("ana@test.com", body.RootElement.GetProperty("email").GetString());
        Assert.Equal(7, body.RootElement.GetProperty("listIds")[0].GetInt64());
        Assert.True(body.RootElement.GetProperty("updateEnabled").GetBoolean());
    }

    [Fact]
    public async Task An_existing_contact_answered_204_is_fine()
    {
        await Subscriber(new RecordingHandler(HttpStatusCode.NoContent)).SubscribeAsync("ana@test.com");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task A_brevo_error_becomes_waitlist_unavailable(HttpStatusCode status)
    {
        var ex = await Assert.ThrowsAsync<ServiceUnavailableException>(
            () => Subscriber(new RecordingHandler(status)).SubscribeAsync("ana@test.com"));

        Assert.Equal("waitlist_unavailable", ex.Code);
    }

    private static BrevoWaitlistSubscriber Subscriber(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri(BrevoWaitlistSubscriber.BaseUrl) },
            Options.Create(new BrevoOptions { ApiKey = "test", WaitlistListId = 7 }),
            NullLogger<BrevoWaitlistSubscriber>.Instance);

    private sealed class RecordingHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public Uri? Uri { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            Uri = request.RequestUri;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent("{\"code\":\"x\",\"message\":\"y\"}") };
        }
    }
}
