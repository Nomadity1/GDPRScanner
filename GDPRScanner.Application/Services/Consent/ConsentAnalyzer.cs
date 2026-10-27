using GDPRScanner.Application.Interfaces.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Findings;

namespace GDPRScanner.Application.Services.Consent;

// Analyzer service that applies a set of rules to the results of a consent scan to identify potential issues
public sealed class ConsentAnalyzer
{
    private readonly IEnumerable<IConsentAnalysisRule> _rules;

    public ConsentAnalyzer(IEnumerable<IConsentAnalysisRule> rules)
    {
        _rules = rules;
    }

    // Filters the findings to remove duplicates and findings with no supporting observations
    // Returns any findings that indicate potential issues (to ScanAnalysisContext)
    public IReadOnlyCollection<Finding> Analyze(
        ConsentAnalysisInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = _rules
            .SelectMany(rule => rule.Evaluate(input))
            .Where(finding =>
                finding.SupportingObservationIds.Count > 0)
            .GroupBy(finding => new
            {
                finding.RuleId,
                ObservationIds = string.Join(
                    ",",
                    finding.SupportingObservationIds
                        .OrderBy(id => id))
            })
            .Select(group => group.First())
            .ToArray();

        input.Context.AddFindings(findings);

        return findings;
    }
}