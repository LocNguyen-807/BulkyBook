using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Text;

namespace BulkyBookBusiness.Services.iServices
{
    public interface IImageStorageService
    {
        Task<string> UploadAsync(IFormFile file);
        Task DeleteAsync(string? imageUrl);
    }
}
