using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Domain.Entities.Findings;

namespace GDPRScanner.Application.Services.PrivacyPolicy;

public sealed class PrivacyPolicyRulesEngine
{
    private readonly IReadOnlyCollection<IAnalysisRule> _rules;

    public PrivacyPolicyRulesEngine(
        IEnumerable<IAnalysisRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        _rules = rules.ToArray();
    }

    // Evaluation method
    public IReadOnlyCollection<Finding> Evaluate(
    ScanAnalysisContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Create a set of existing keys for findings to avoid duplicates
        var existingKeys = context.Findings
            .Select(f => CreateKey(
                f.RuleId,
                f.SupportingObservationIds))
            .ToHashSet();

        // Evaluate each rule and collect new findings, ensuring no duplicates based on the existing keys
        var newFindings = _rules
            .SelectMany(rule => rule.Evaluate(context))
            .Where(f => existingKeys.Add(
                CreateKey(f.RuleId, f.SupportingObservationIds)))
            .ToList();

        context.AddFindings(newFindings);

        return newFindings;
    }
    
    // Helper method to create a unique key for a finding based on its rule ID and supporting observation IDs
    private static string CreateKey(
        string ruleId,
        IEnumerable<Guid> observationIds)
    {
        return $"{ruleId}:{string.Join(",", observationIds.Order())}";
    }
}
