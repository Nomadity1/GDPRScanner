using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Scanning;

namespace GDPRScanner.Application.Services.Forms
{
    public sealed class FormRulesEngine : IFormAnalysisRule
    {
        private readonly IReadOnlyCollection<IFormAnalysisRule> _rules;

        public FormRulesEngine(IEnumerable<IFormAnalysisRule> rules)
        {
            _rules = rules?.ToArray() ?? throw new ArgumentNullException(nameof(rules));
        }

        // Evaluation method 
        public IReadOnlyCollection<Finding> Evaluate(ScanAnalysisContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            // Create a set of existing keys for findings to avoid duplicates
            var existingKeys = context.Findings
                .Select(f => CreateKey(f.RuleId, f.SupportingObservationIds))
                .ToHashSet();

            // Evaluate each rule and collect new findings, ensuring no duplicates based on the existing keys
            var newFindings = _rules
                .SelectMany(rule => rule.Evaluate(context))
                .Where(f => existingKeys.Add(CreateKey(f.RuleId, f.SupportingObservationIds)))
                .ToList();
            context.AddFindings(newFindings);
            return newFindings;
        }

        // Helper method to create a unique key for a finding based on its rule ID and supporting observation IDs
        private static string CreateKey(string ruleId, 
            IEnumerable<Guid> observationIds)
        {
            var sortedIds = observationIds.OrderBy(id => id);
            return $"{ruleId}:{string.Join(",", sortedIds)}";
        }
    }
}
