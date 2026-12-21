using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json.Linq;

namespace VAB.Services
{
    public sealed class PdfCoService : IPdfCoService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<PdfCoService> _logger;

        public PdfCoService(
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            ILogger<PdfCoService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<PdfCoResult> UploadAndExtractAsync(IFormFile file, CancellationToken cancellationToken = default)
        {
            var apiKey = _configuration["PdfCo:ApiKey"]?.Trim();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                _logger.LogError("PdfCo:ApiKey n'est pas configure.");
                return new PdfCoResult(false, null, "Le service d'extraction PDF n'est pas configure.");
            }

            try
            {
                var client = _httpClientFactory.CreateClient("PdfCo");
                client.DefaultRequestHeaders.Remove("x-api-key");
                client.DefaultRequestHeaders.Add("x-api-key", apiKey);

                using var uploadContent = new MultipartFormDataContent();
                await using var stream = file.OpenReadStream();
                var fileContent = new StreamContent(stream);
                fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
                uploadContent.Add(fileContent, "file", file.FileName);

                using var uploadResponse = await client.PostAsync(
                    "https://api.pdf.co/v1/file/upload",
                    uploadContent,
                    cancellationToken);

                var uploadJson = await uploadResponse.Content.ReadAsStringAsync(cancellationToken);
                if (!uploadResponse.IsSuccessStatusCode)
                {
                    _logger.LogError("pdf.co upload returned HTTP {StatusCode}: {Response}", (int)uploadResponse.StatusCode, uploadJson);
                    return new PdfCoResult(false, null, "Le service pdf.co a refuse le fichier.");
                }

                JObject? uploadObject;
                try
                {
                    uploadObject = JObject.Parse(uploadJson);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "pdf.co returned an invalid upload response.");
                    return new PdfCoResult(false, null, "Le service pdf.co a renvoyé une réponse invalide.");
                }

                var uploadError = uploadObject.Value<bool?>("error") ?? true;
                var uploadedUrl = uploadObject.Value<string>("url");
                if (uploadError || string.IsNullOrWhiteSpace(uploadedUrl))
                {
                    _logger.LogWarning("pdf.co upload error response: {Response}", uploadJson);
                    return new PdfCoResult(false, null, "Le téléchargement du PDF auprès de pdf.co a échoué.");
                }

                var payload = new
                {
                    url = uploadedUrl,
                    pages = "0-",
                    inline = true,
                    async = false,
                    tableDetection = true,
                    outputFormat = "json"
                };

                using var extractionContent = new StringContent(
                    Newtonsoft.Json.JsonConvert.SerializeObject(payload),
                    Encoding.UTF8,
                    "application/json");

                using var extractionResponse = await client.PostAsync(
                    "https://api.pdf.co/v1/pdf/convert/to/json",
                    extractionContent,
                    cancellationToken);

                var extractionJson = await extractionResponse.Content.ReadAsStringAsync(cancellationToken);
                if (!extractionResponse.IsSuccessStatusCode)
                {
                    _logger.LogError("pdf.co extraction returned HTTP {StatusCode}: {Response}", (int)extractionResponse.StatusCode, extractionJson);
                    return new PdfCoResult(false, null, "Le service pdf.co n'a pas pu extraire le contenu du PDF.");
                }

                JObject? extractionObject;
                try
                {
                    extractionObject = JObject.Parse(extractionJson);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "pdf.co returned an invalid extraction response.");
                    return new PdfCoResult(false, null, "Le service pdf.co a renvoyé une réponse invalide.");
                }

                var extractionError = extractionObject.Value<bool?>("error") ?? true;
                var extractedBody = extractionObject["body"]?.ToString();
                if (extractionError || string.IsNullOrWhiteSpace(extractedBody))
                {
                    _logger.LogWarning("pdf.co extraction error response: {Response}", extractionJson);
                    return new PdfCoResult(false, null, "L'extraction du tableau a échoué.");
                }

                return new PdfCoResult(true, extractedBody, null);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning("pdf.co request timed out.");
                return new PdfCoResult(false, null, "Le service pdf.co met trop de temps à répondre.");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Could not communicate with pdf.co.");
                return new PdfCoResult(false, null, "Le service pdf.co est temporairement indisponible.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected pdf.co integration error.");
                return new PdfCoResult(false, null, "Une erreur s'est produite lors de l'extraction.");
            }
        }
    }
}
