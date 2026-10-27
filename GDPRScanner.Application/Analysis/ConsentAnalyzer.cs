using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Findings;

namespace GDPRScanner.Application.Services.Consent;

public sealed class ConsentAnalyzer
{
    private readonly IEnumerable<IConsentAnalysisRule> _analysisRules;

    public ConsentAnalyzer(IEnumerable<IConsentAnalysisRule> rules)
    {
        _analysisRules = rules;
    }

    public IReadOnlyCollection<Finding> Analyze(
        ConsentAnalysisInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = _analysisRules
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