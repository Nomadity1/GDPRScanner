using PolicyDocument = GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicy;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;

/// <summary>
/// Extracts readable text and metadata from a bounded text-based PDF without executing document content.
/// Uses page content order with whitespace recovery and preserves page boundaries.
/// Empty, image-only, encrypted or malformed documents cannot be silently treated as valid policy text.
/// </summary>
internal static class PdfPolicyTextExtractor
{
    internal static PolicyDocument Extract(
        byte[] bytes, Guid observationId, string finalUrl, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            using var document = PdfDocument.Open(bytes);
            if (document.NumberOfPages > 200)
                throw new HttpRequestException("The policy PDF exceeds the supported limit of 200 pages.");

            var text = new StringBuilder();
            foreach (var page in document.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                text.AppendLine(ContentOrderTextExtractor.GetText(page));
                text.AppendLine();
                if (text.Length > 2_000_000)
                    throw new HttpRequestException("The policy PDF contains more text than supported.");
            }
            var content = text.ToString().Trim();
            if (string.IsNullOrWhiteSpace(content))
                throw new HttpRequestException("The policy PDF contains no readable text. Image-only PDFs require OCR.");

            cancellationToken.ThrowIfCancellationRequested();
            return new PolicyDocument
            {
                ObservationId = observationId,
                FinalUrl = finalUrl,
                PageTitle = string.IsNullOrWhiteSpace(document.Information.Title)
                    ? "Privacy policy (PDF)" : document.Information.Title.Trim(),
                Text = content,
                RetrievedAtUtc = DateTimeOffset.UtcNow
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not HttpRequestException)
        {
            throw new HttpRequestException("The policy PDF could not be read. It may be damaged or password-protected.", exception);
        }
    }
}
