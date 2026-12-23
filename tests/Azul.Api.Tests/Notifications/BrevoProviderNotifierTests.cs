using System.Net;
using System.Text.Json;
using Azul.Api.Services.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Azul.Api.Tests.Notifications;

// The call to Brevo, without the network: a fake handler answers and keeps the request.
public class BrevoProviderNotifierTests
{
    private static readonly ProviderPublishedNotice Published = new(42, "ana@test.com", "Ana", "Ana Test", "k7Qx2mPa");

    [Fact]
    public async Task Published_email_posts_the_template_with_the_owner_and_the_links()
    {
        var handler = new RecordingHandler(HttpStatusCode.Created);

        await Notifier(handler).SendProviderPublishedAsync(Published);

        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("https://api.brevo.com/v3/smtp/email", handler.Uri?.ToString());
        using var body = JsonDocument.Parse(handler.Body!);
        var root = body.RootElement;
        Assert.Equal(11, root.GetProperty("templateId").GetInt64());
        Assert.Equal("ana@test.com", root.GetProperty("to")[0].GetProperty("email").GetString());
        Assert.Equal("Ana", root.GetProperty("to")[0].GetProperty("name").GetString());
        var parameters = root.GetProperty("params");
        Assert.Equal("Ana", parameters.GetProperty("name").GetString());
        Assert.Equal("Ana Test", parameters.GetProperty("providerName").GetString());
        Assert.Equal("https://azul.test/mi-ficha", parameters.GetProperty("myProviderUrl").GetString());
        Assert.Equal("https://azul.test/prestadores/k7Qx2mPa", parameters.GetProperty("publicUrl").GetString());
    }

    [Fact]
    public async Task New_ficha_email_goes_to_the_admin_with_the_panel_link()
    {
        var handler = new RecordingHandler(HttpStatusCode.Created);

        await Notifier(handler).SendNewProviderAsync(new NewProviderNotice(42, "Ana Test"));

        using var body = JsonDocument.Parse(handler.Body!);
        var root = body.RootElement;
        Assert.Equal(12, root.GetProperty("templateId").GetInt64());
        Assert.Equal("admin@azul.test", root.GetProperty("to")[0].GetProperty("email").GetString());
        Assert.Equal("https://azul.test/admin/proveedores/42",
            root.GetProperty("params").GetProperty("adminUrl").GetString());
    }

    [Fact]
    public async Task Without_a_template_id_nothing_is_sent()
    {
        var handler = new RecordingHandler(HttpStatusCode.Created);

        await Notifier(handler, publishedTemplateId: 0).SendProviderPublishedAsync(Published);

        Assert.Null(handler.Method);
    }

    [Fact]
    public async Task Without_an_admin_email_the_new_ficha_email_is_not_sent()
    {
        var handler = new RecordingHandler(HttpStatusCode.Created);

        await Notifier(handler, adminEmail: "").SendNewProviderAsync(new NewProviderNotice(42, "Ana Test"));

        Assert.Null(handler.Method);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task A_brevo_error_throws(HttpStatusCode status)
    {
        await Assert.ThrowsAsync<HttpRequestException>(
            () => Notifier(new RecordingHandler(status)).SendProviderPublishedAsync(Published));
    }

    private static BrevoProviderNotifier Notifier(HttpMessageHandler handler, long publishedTemplateId = 11,
        string adminEmail = "admin@azul.test") =>
        new(new HttpClient(handler) { BaseAddress = new Uri(BrevoProviderNotifier.BaseUrl) },
            Options.Create(new NotificationOptions
            {
                SiteUrl = "https://azul.test/",
                AdminEmail = adminEmail,
                ProviderPublishedTemplateId = publishedTemplateId,
                NewProviderTemplateId = 12
            }),
            NullLogger<BrevoProviderNotifier>.Instance);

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
            return new HttpResponseMessage(status) { Content = new StringContent("{\"messageId\":\"x\"}") };
        }
    }
}
