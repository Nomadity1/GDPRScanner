using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Enums.Forms; 

namespace GDPRScanner.Application.Rules.Forms;

// Class to detect and generate findings if a form contains fields that are classified as collecting personal information
public sealed class FormFieldObviousCategoryRule : IFormAnalysisRule
{
    // Unique identifier for the rule
    public string RuleId => "FORM-004";

    // Private field for categories that provide a clear indication personal information collection
    private static readonly HashSet<FormFieldCategory>
        PersonalInformationCategories =
        [
            FormFieldCategory.Name,
            FormFieldCategory.Email,
            FormFieldCategory.Phone,
            FormFieldCategory.Address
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

            // Select fields with categorised with clear personal information indicator
            var personalInformationFields = validFields
                .Where(field =>
                    PersonalInformationCategories.Contains(field.Category))
                .ToArray();

            // Collect distinct categories found and describe them
            if (personalInformationFields.Length > 0)
            {
                var categories = personalInformationFields
                    .Select(field => field.Category)
                    .Distinct()
                    .OrderBy(category => category.ToString());

                var categoryNames = string.Join(", ", categories);

                // Add a finding for the form with the distinct field categories found 
                findings.Add(
                    new Finding(
                        RuleId,
                        FindingType.Observed,
                        "Form fields indicate personal information collection",
                        $"The form contains {personalInformationFields.Length} " +
                        $"field(s) with clear personal information indicators: " +
                        $"{categoryNames}. These technical observations are " +
                        "based on field metadata and do not establish what " +
                        "information is actually collected. Manual review is recommended.",
                        personalInformationFields.Select(
                            field => field.FormFieldId)
                    ));
            }
        }
        return findings;
    }
}
