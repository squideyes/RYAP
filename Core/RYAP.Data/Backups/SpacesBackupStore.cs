using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using RYAP.Core.Backups;

namespace RYAP.Data.Backups;

/// <summary>Backups in a DigitalOcean Spaces bucket (S3-compatible), under a prefix such as "backups/".</summary>
public sealed class SpacesBackupStore(IAmazonS3 s3, string bucket, string prefix) : IBackupStore
{
    /// <summary>A client for Spaces: its endpoint (https://nyc3.digitaloceanspaces.com) and a key for the bucket.</summary>
    public static AmazonS3Client CreateClient(Uri serviceUrl, string accessKey, string secretKey) =>
        new(new BasicAWSCredentials(accessKey, secretKey), new AmazonS3Config
        {
            ServiceURL = serviceUrl.AbsoluteUri,
            // Spaces ignores the region, but the SDK signs with one.
            AuthenticationRegion = "us-east-1",
            // https://nyc3.digitaloceanspaces.com/bucket/key rather than bucket.nyc3...: Spaces takes
            // both, and a local MinIO only this one.
            ForcePathStyle = true,
            // Spaces doesn't take the SDK's newer default checksums.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        });

    public async Task UploadAsync(string name, Stream content, CancellationToken cancellationToken)
    {
        await s3.PutObjectAsync(new PutObjectRequest
        {
            BucketName = bucket,
            Key = prefix + name,
            InputStream = content,
            AutoCloseStream = false,
            ContentType = "application/zip",
            CannedACL = S3CannedACL.Private
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
    {
        var names = new List<string>();
        var request = new ListObjectsV2Request { BucketName = bucket, Prefix = prefix };
        ListObjectsV2Response response;

        do
        {
            response = await s3.ListObjectsV2Async(request, cancellationToken).ConfigureAwait(false);
            names.AddRange((response.S3Objects ?? []).Select(o => o.Key[prefix.Length..]));
            request.ContinuationToken = response.NextContinuationToken;
        }
        while (response.IsTruncated == true);

        return names;
    }

    public async Task DeleteAsync(string name, CancellationToken cancellationToken) =>
        await s3.DeleteObjectAsync(bucket, prefix + name, cancellationToken).ConfigureAwait(false);
}
