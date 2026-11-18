
using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Enums.Forms; 

namespace GDPRScanner.Application.Rules.Forms;

// Class to detect and generate findings if a form contains fields that are classified as collecting personal information
public sealed class FormFieldCategoryRule : IFormAnalysisRule
{
    public string RuleId => "FORM-004";

    public IReadOnlyCollection<Finding> Evaluate(
        ScanAnalysisContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var findings = new List<Finding>();

        foreach (var form in context.FormObservations)
        {
            var classifiedFields = form.FieldObservations
                .Where(field =>
                    field.FormFieldId != Guid.Empty &&
                    field.Category != FormFieldCategory.Unknown)
                .DistinctBy(field => field.FormFieldId)
                .ToArray();

            if (classifiedFields.Length == 0)
                continue;

            var categories = classifiedFields
                .Select(field => field.Category.ToString())
                .Distinct()
                .OrderBy(category => category)
                .ToArray();

            var categoryDescription = string.Join(", ", categories);

            findings.Add(new Finding(
                RuleId,
                FindingType.Observed,
                "Form fields indicate personal information collection",
                $"The form contains {classifiedFields.Length} field(s) " +
                $"classified as: {categoryDescription}. " +
                "These are technical observations based on field " +
                "metadata and do not establish the actual data collected. " + 
                "Manual review is advised.",
                classifiedFields.Select(field => field.FormFieldId)
            )
            {
                FormFieldCategories = categories
            });
        }

        return findings;
    }
}
