using BulkyBookBusiness.Services.iServices;
using BulkyBookModels.Configuration;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Text;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace BulkyBookBusiness.Services
{
    public class NeonImageStorageService : IImageStorageService
    {
        private readonly IAmazonS3 _s3Client;
        private readonly NeonStorageOptions _options;

        public NeonImageStorageService(
            IAmazonS3 s3Client,
            IOptions<NeonStorageOptions> options)
        {
            _s3Client = s3Client;
            _options = options.Value;
        }


        public async Task DeleteAsync(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
                return;

            if (!Uri.TryCreate(
                imageUrl,
                UriKind.Absolute,
                out var uri))
                return;

            var prefix = "/" + _options.BucketName + "/";

            var path = Uri.UnescapeDataString(uri.AbsolutePath);

            if (!path.StartsWith(
                prefix,
                StringComparison.Ordinal))
                return;

            var objectKey = path.Substring(prefix.Length);

            if (string.IsNullOrWhiteSpace(objectKey))
                return;

            await _s3Client.DeleteObjectAsync(
                new DeleteObjectRequest
                {
                    BucketName = _options.BucketName,
                    Key = objectKey
                });
        }

        public async Task<string> UploadAsync(IFormFile file)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("Image is empty.");

            // Limit image size to 5 MB
            if (file.Length > 5 * 1024 * 1024)
                throw new ArgumentException("Image must not exceed 5 MB.");

            var allowedTypes = new[]
            {
                "image/jpeg",
                "image/png",
                "image/webp"
            };

            if (!allowedTypes.Contains(file.ContentType.ToLowerInvariant()))
                throw new ArgumentException("Unsupported image format.");

            var extension = Path.GetExtension(file.FileName)
                .ToLowerInvariant();

            var allowedExtensions = new[]
            {
                ".jpg", ".jpeg", ".png", ".webp"
            };

            if (!allowedExtensions.Contains(extension))
                throw new ArgumentException("Invalid image extension.");

            // Generate a unique object key
            var fileName = Guid.NewGuid().ToString("N") + extension;

            var objectKey = $"images/products/{fileName}";

            using var stream = file.OpenReadStream();

            var request = new PutObjectRequest
            {
                BucketName = _options.BucketName,
                Key = objectKey,
                InputStream = stream,
                ContentType = file.ContentType
            };

            await _s3Client.PutObjectAsync(request);

            // Public bucket URL
            return $"{_options.Endpoint.TrimEnd('/')}/" +
                   $"{_options.BucketName}/{objectKey}";
        }
    }
}
