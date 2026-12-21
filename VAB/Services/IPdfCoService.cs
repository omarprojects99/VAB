using Microsoft.AspNetCore.Http;

namespace VAB.Services
{
    public interface IPdfCoService
    {
        Task<PdfCoResult> UploadAndExtractAsync(IFormFile file, CancellationToken cancellationToken = default);
    }

    public sealed record PdfCoResult(bool Success, string? JsonData, string? ErrorMessage);
}
