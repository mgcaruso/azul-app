namespace Azul.Api.Services.Images;

// Cloudflare R2 settings (section "R2"). AccessKeyId and SecretAccessKey are secrets: user-secrets in development,
// Secret Manager in production. AccountId and Bucket are not secret.
public class R2Options
{
    public string AccountId { get; set; } = "";
    public string AccessKeyId { get; set; } = "";
    public string SecretAccessKey { get; set; } = "";
    public string Bucket { get; set; } = "";
}
