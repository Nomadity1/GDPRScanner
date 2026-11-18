using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Enums.Forms; 

namespace GDPRScanner.Application.Rules.Forms;

// Class to detect and generate findings if a form contains fields that are classified as collecting personal information
public sealed class FormFieldUnclassifiedCategoryRule : IFormAnalysisRule
{
    // Unique identifier for the rule
    public string RuleId => "FORM-005";

    // Private field for fields with unknown or free text categories
    // require manual review to determine if they collect personal information
    private static readonly HashSet<FormFieldCategory>
       ManualReviewCategories =
       [
           FormFieldCategory.FreeText,
           FormFieldCategory.Unknown
       ];

    // Call the Evaluate method 
    public IReadOnlyCollection<Finding> Evaluate(
        ScanAnalysisContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // List findings
        var findings = new List<Finding>();

        // Iterate through each form observation identify fields 
        foreach (var form in context.FormObservations)
        {
            // Search all fields
            var validFields = form.FieldObservations
                .Where(field => field.FormFieldId != Guid.Empty)
                .DistinctBy(field => field.FormFieldId)
                .ToArray();

            // Select fields categories as unknown or free text that require manual review
            var manualReviewFields = validFields
                .Where(field =>
                    ManualReviewCategories.Contains(field.Category))
                .ToArray();

            // Collect distinct categories found and describe them for fields that require manual review
            if (manualReviewFields.Length > 0)
            {
                var categories = manualReviewFields
                    .Select(field => field.Category)
                    .Distinct()
                    .OrderBy(category => category.ToString());

                var categoryNames = string.Join(", ", categories);

                // Add a finding for the form with the unknown or free text field categories found that require manual review
                findings.Add(
                    new Finding(
                        RuleId,
                        FindingType.ManualReviewRequired,
                        "Form fields require manual review",
                        $"The form contains {manualReviewFields.Length} " +
                        $"field(s) that could not be assessed as clear " +
                        $"personal information indicators: {categoryNames}. " +
                        "Manual review is required to determine whether " +
                        "personal information may be collected.",
                        manualReviewFields.Select(
                            field => field.FormFieldId)
                    ));
            }
        }
        return findings;
    }
}
