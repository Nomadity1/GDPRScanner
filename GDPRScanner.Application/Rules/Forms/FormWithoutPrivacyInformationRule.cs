
using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Application.Rules.Forms;

// GDPR requirement: Privacy policy information must be provided to users when personal data is collected via forms 
// Class to detect and generate findings if privacy information is absent nearby forms
public sealed class FormWithoutPrivacyInformationRule : IFormAnalysisRule
{
    public string RuleId => "FORM-002";
    public IReadOnlyCollection<Finding> Evaluate(
        ScanAnalysisContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var formsWithoutPrivacyInformation =
            context.FormObservations
                .Where(form =>
                    form.FormId != Guid.Empty &&
                    form.PrivacyInformationCheckCompleted &&
                    !form.PrivacyLinkFound &&
                    !form.PrivacyTextFound &&
                    !form.AssociationIsUnclear)
                .ToArray();

        if (formsWithoutPrivacyInformation.Length == 0)
            return Array.Empty<Finding>();

        return formsWithoutPrivacyInformation
            .Select(form => new Finding(
                RuleId,
                FindingType.PotentialIssue,
                "No privacy information detected near form",
                "No privacy link or privacy-related text was detected " +
                "in the inspected area around this form. Review whether " +
                "relevant privacy information is provided to the user.",
                new[] { form.FormId }
            ))
            .ToArray();
    }
}
