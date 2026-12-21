using Microsoft.AspNetCore.Mvc;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using VAB.Models;
using VAB.Data;
using Microsoft.EntityFrameworkCore;
using VAB.Services;

public class PdfController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<PdfController> _logger;
    private readonly IPdfCoService _pdfCoService;
    private const long MaxUploadSize = 10 * 1024 * 1024;

    public PdfController(ApplicationDbContext context, ILogger<PdfController> logger, IPdfCoService pdfCoService)
    {
        _context = context;
        _logger = logger;
        _pdfCoService = pdfCoService;
    }

    [HttpPost]
    public async Task<IActionResult> ExtractTable(IFormFile uploadedFile)
    {
        if (uploadedFile == null || uploadedFile.Length == 0)
        {
            TempData["Error"] = "Veuillez sélectionner un fichier PDF valide.";
            return RedirectToAction("Extract", "AgentSaisie");
        }

        if (uploadedFile.Length > MaxUploadSize)
        {
            TempData["Error"] = "Le fichier PDF ne doit pas dépasser 10 Mo.";
            return RedirectToAction("Extract", "AgentSaisie");
        }

        var extension = Path.GetExtension(uploadedFile.FileName);
        if (!string.Equals(extension, ".pdf", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uploadedFile.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
        {
            TempData["Error"] = "Seuls les fichiers PDF sont acceptés.";
            return RedirectToAction("Extract", "AgentSaisie");
        }

        try
        {
            await using var signatureStream = uploadedFile.OpenReadStream();
            var signature = new byte[5];
            var bytesRead = await signatureStream.ReadAsync(signature, 0, signature.Length);
            if (bytesRead != signature.Length ||
                Encoding.UTF8.GetString(signature) != "%PDF-")
            {
                TempData["Error"] = "Le fichier fourni n'est pas un PDF valide.";
                return RedirectToAction("Extract", "AgentSaisie");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erreur lors de la validation de la signature du PDF.");
            TempData["Error"] = "Le fichier PDF n'a pas pu être validé.";
            return RedirectToAction("Extract", "AgentSaisie");
        }

        try
        {
            var extractionResult = await _pdfCoService.UploadAndExtractAsync(uploadedFile, HttpContext.RequestAborted);
            if (!extractionResult.Success)
            {
                TempData["Error"] = extractionResult.ErrorMessage ?? "Une erreur s'est produite lors de l'extraction.";
                return RedirectToAction("Extract", "AgentSaisie");
            }

            var tableData = ParseJsonToTable(extractionResult.JsonData!);

            // Store data in session instead of TempData to avoid header size issues
            HttpContext.Session.SetString("TableData", Newtonsoft.Json.JsonConvert.SerializeObject(tableData));
            HttpContext.Session.SetString("RawJson", extractionResult.JsonData!);
            HttpContext.Session.SetString("FileName", uploadedFile.FileName);

            ViewBag.TableData = tableData;
            ViewBag.RawJson = extractionResult.JsonData;
            ViewBag.FileName = uploadedFile.FileName;

            return View("TableResult");
        }
        catch (Exception ex)
        {
            TempData["Error"] = "Une erreur s'est produite lors de l'extraction.";
            return RedirectToAction("Extract", "AgentSaisie");
        }
    }

    [HttpPost]
    public async Task<IActionResult> SaveExtractedData()
    {
        try
        {
            // Get the table data from Session
            var tableDataJson = HttpContext.Session.GetString("TableData");
            var rawJson = HttpContext.Session.GetString("RawJson");
            var fileName = HttpContext.Session.GetString("FileName");

            if (string.IsNullOrEmpty(tableDataJson) || string.IsNullOrEmpty(rawJson))
            {
                return Json(new { success = false, message = "Aucune donnée à sauvegarder. Veuillez extraire un nouveau fichier." });
            }

            var tableData = Newtonsoft.Json.JsonConvert.DeserializeObject<List<List<string>>>(tableDataJson);

            // Generate a unique number for this extraction
            var numero = GenerateUniqueNumber();
            var currentUser = User.Identity?.Name ?? "Utilisateur inconnu";

            // Create new ExtractedPdfData record
            var extractedData = new ExtractedPdfData
            {
                Numero = numero,
                FileName = fileName ?? "Fichier inconnu",
                DateExtraction = DateTime.Now,
                JsonData = rawJson,
                Description = $"Extrait de {fileName ?? "fichier"}",
                IsProcessed = false,
                ExtractedBy = currentUser,
                Notes = "Extraction simple de tableau"
            };

            _context.ExtractedPdfData.Add(extractedData);
            await _context.SaveChangesAsync();

            // Save table data as simple items
            var itemCount = await SaveTableItems(tableData, extractedData.Id, numero);

            // Clear session data after successful save
            HttpContext.Session.Remove("TableData");
            HttpContext.Session.Remove("RawJson");
            HttpContext.Session.Remove("FileName");

            return Json(new
            {
                success = true,
                message = "Données sauvegardées avec succès",
                numero = numero,
                id = extractedData.Id,
                itemCount = itemCount,
                extractedBy = currentUser
            });
        }
        catch (Exception ex)
        {
                _logger.LogError(ex, "Une erreur inattendue s'est produite.");
                _logger.LogError(ex, "Une erreur inattendue s'est produite.");
            return Json(new
            {
                success = false,
                message = "Une erreur s'est produite lors de la sauvegarde."
            });
        }
    }

    private List<List<string>> ParseJsonToTable(string jsonData)
    {
        var table = new List<List<string>>();

        try
        {
            var jsonObject = JObject.Parse(jsonData);
            var rows = jsonObject["document"]?["page"]?["row"];

            if (rows != null)
            {
                JArray rowArray = rows is JArray ? (JArray)rows : new JArray(rows);

                foreach (JToken row in rowArray)
                {
                    var tableRow = new List<string>();
                    var columns = row["column"];

                    if (columns != null)
                    {
                        JArray columnArray = columns is JArray ? (JArray)columns : new JArray(columns);

                        foreach (JToken column in columnArray)
                        {
                            var text = GetTextFromColumn(column);
                            tableRow.Add(text);
                        }
                    }

                    table.Add(tableRow);
                }
            }
        }
        catch (Exception ex)
        {
                _logger.LogError(ex, "Une erreur inattendue s'est produite.");
        }

        return table;
    }

    private string GetTextFromColumn(JToken column)
    {
        try
        {
            var text = column?["text"];
            if (text == null) return "";

            if (text.Type == JTokenType.Object)
            {
                return text["#text"]?.ToString() ?? "";
            }
            else
            {
                return text.ToString();
            }
        }
        catch
        {
            return "";
        }
    }

    private async Task<int> SaveTableItems(List<List<string>> tableData, int extractedPdfDataId, string extractionNumber)
    {
        var items = new List<ExtractedPdfItem>();
        var itemCounter = 1;

        for (int rowIndex = 0; rowIndex < tableData.Count; rowIndex++)
        {
            var row = tableData[rowIndex];
            for (int colIndex = 0; colIndex < row.Count; colIndex++)
            {
                var cellText = row[colIndex];
                if (!string.IsNullOrWhiteSpace(cellText))
                {
                    // Generate a unique item code
                    var itemCode = GenerateItemCode(extractionNumber, itemCounter);

                    // Try to parse numeric values for prices and quantities
                    decimal unitPrice = 0;
                    decimal totalPrice = 0;
                    decimal quantity = 0;

                    // Simple parsing attempt - you can enhance this logic based on your data structure
                    if (decimal.TryParse(cellText.Replace(",", "."), out decimal numericValue))
                    {
                        // If it's a numeric value, assume it could be a price or quantity
                        if (numericValue > 0 && numericValue < 1000)
                        {
                            quantity = numericValue;
                        }
                        else if (numericValue >= 1000)
                        {
                            totalPrice = numericValue;
                            unitPrice = numericValue; // Set same value for now
                        }
                    }

                    var item = new ExtractedPdfItem
                    {
                        ExtractedPdfDataId = extractedPdfDataId,
                        ItemCode = itemCode, // Now properly set
                        ItemName = cellText.Length > 200 ? cellText.Substring(0, 200) : cellText,
                        ItemDescription = cellText,
                        RowNumber = rowIndex + 1,
                        ColumnNumber = colIndex + 1,
                        RawData = cellText,
                        Category = "Général",
                        UnitPrice = unitPrice,
                        TotalPrice = totalPrice,
                        Quantity = quantity
                    };

                    items.Add(item);
                    itemCounter++;
                }
            }
        }

        if (items.Any())
        {
            // Save in batches to avoid large transactions
            const int batchSize = 50;
            for (int i = 0; i < items.Count; i += batchSize)
            {
                var batch = items.Skip(i).Take(batchSize).ToList();
                _context.ExtractedPdfItems.AddRange(batch);
                await _context.SaveChangesAsync();
            }
        }

        return items.Count;
    }

    private string GenerateItemCode(string extractionNumber, int itemCounter)
    {
        // Generate a unique item code based on extraction number and item counter
        return $"{extractionNumber}-ITEM-{itemCounter:D4}";
    }

    private string GenerateUniqueNumber()
    {
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var random = new Random().Next(1000, 9999);
        return $"PDF-{timestamp}-{random}";
    }

    public IActionResult TableResult()
    {
        return View();
    }

    public async Task<IActionResult> ViewExtractions()
    {
        var extractions = await _context.ExtractedPdfData
            .Include(e => e.ExtractedItems)
            .OrderByDescending(e => e.DateExtraction)
            .ToListAsync();

        return View(extractions);
    }

    [HttpGet]
    public async Task<IActionResult> GetExtractionDetails(int id)
    {
        try
        {
            var extraction = await _context.ExtractedPdfData
                .Include(e => e.ExtractedItems)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (extraction == null)
            {
                return NotFound();
            }

            // Parse the JSON to recreate the table
            var tableData = ParseJsonToTable(extraction.JsonData);
            ViewBag.TableData = tableData;
            ViewBag.Extraction = extraction;

            return PartialView("_ExtractionDetails", extraction);
        }
        catch (Exception ex)
        {
                _logger.LogError(ex, "Une erreur inattendue s'est produite.");
            return BadRequest("Erreur lors du chargement des détails");
        }
    }

    [HttpPost]
    public async Task<IActionResult> DeleteExtraction(int id)
    {
        try
        {
            var extraction = await _context.ExtractedPdfData
                .Include(e => e.ExtractedItems)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (extraction == null)
            {
                return Json(new { success = false, message = "Extraction non trouvée" });
            }

            _context.ExtractedPdfData.Remove(extraction);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Extraction supprimée" });
        }
        catch (Exception ex)
        {
                _logger.LogError(ex, "Une erreur inattendue s'est produite.");
            return Json(new { success = false, message = "Une erreur s'est produite" });
        }
    }
}
