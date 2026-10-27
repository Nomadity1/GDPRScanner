using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Findings;

namespace GDPRScanner.Application.Abstractions.Consent;

// Contract for consent rules 
public interface IConsentAnalysisRule
{
    string RuleId { get; }

    IEnumerable<Finding> Evaluate(ConsentAnalysisInput input);
}