
using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Application.Rules.Forms;

// Class to detect the presence of forms on a webpage and generate findings accordingly
// One form => One observation 
public sealed class FormDetectedRule : IFormAnalysisRule 
{
    public string RuleId => "FORM-001";
    public IReadOnlyCollection<Finding> Evaluate(
        ScanAnalysisContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var forms = context.FormObservations
            .Where(form => form.FormId != Guid.Empty)
            .DistinctBy(form => form.FormId)
            .ToArray();

        if (forms.Length == 0)
            return [];

        return forms.Select(form => new Finding(
            RuleId,
            FindingType.Observed,
            "Form detected",
            "A form element was detected on the scanned webpage. " +
            "Its action, method and available input fields were recorded.",
            new[] { form.FormId }
        )).ToArray();
    }
}
