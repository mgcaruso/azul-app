using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace Azul.Api.Services.Images;

// Production storage: Cloudflare R2 through its S3-compatible API. The CDN on our own domain serves the files.
public sealed class R2ImageStorage(IOptions<R2Options> options) : IImageStorage, IDisposable
{
    // A key is never reused (every upload gets a new one), so the CDN and browsers can keep a file for a year.
    private const string CacheControl = "public, max-age=31536000, immutable";

    private readonly string bucket = options.Value.Bucket;
    private readonly AmazonS3Client s3 = CreateClient(options.Value);

    public async Task SaveAsync(string key, Stream content, string contentType)
    {
        var request = new PutObjectRequest
        {
            BucketName = bucket,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            // R2 does not support the streaming signature and default checksums the AWS SDK sends.
            DisablePayloadSigning = true,
            DisableDefaultChecksumValidation = true
        };
        request.Headers.CacheControl = CacheControl;

        await s3.PutObjectAsync(request);
    }

    public async Task DeleteAsync(string key)
    {
        await s3.DeleteObjectAsync(bucket, key);
    }

    // R2 has no "move": copy to deleted/{key}, then delete the original. If the copy fails, nothing is deleted.
    public async Task ArchiveAsync(string key)
    {
        try
        {
            await s3.CopyObjectAsync(new CopyObjectRequest
            {
                SourceBucket = bucket,
                SourceKey = key,
                DestinationBucket = bucket,
                DestinationKey = ImageStorageExtensions.DeletedKeyFor(key)
            });
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return;
        }

        await s3.DeleteObjectAsync(bucket, key);
    }

    public void Dispose() => s3.Dispose();

    private static AmazonS3Client CreateClient(R2Options r2)
    {
        var config = new AmazonS3Config
        {
            ServiceURL = $"https://{r2.AccountId}.r2.cloudflarestorage.com",
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };
        return new AmazonS3Client(new BasicAWSCredentials(r2.AccessKeyId, r2.SecretAccessKey), config);
    }
}
