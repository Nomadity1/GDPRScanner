using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Application.Rules.Forms;

// Class to detect and generate findings if a connection between a form and privacy policy information is unclear
public sealed class UnclearPrivacyInformationRule : IFormAnalysisRule
{
    public string RuleId => "FORM-003";

    public IReadOnlyCollection<Finding> Evaluate(
        ScanAnalysisContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var unclearForms = context.FormObservations
            .Where(form =>
                form.FormId != Guid.Empty &&
                form.PrivacyInformationCheckCompleted &&
                form.AssociationIsUnclear)
            .ToArray();

        if (unclearForms.Length == 0)
            return [];

        return unclearForms.Select(form => new Finding(
            RuleId,
            FindingType.ManualReviewRequired,
            "Privacy information association is unclear",
            "Privacy-related information was detected, but its " +
            "relationship to this form could not be established " +
            "with sufficient certainty. Manual review is required.",
            new[] { form.FormId }
        )).ToArray();
    }
}
