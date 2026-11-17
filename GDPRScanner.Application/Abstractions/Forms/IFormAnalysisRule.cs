using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Scanning;

namespace GDPRScanner.Application.Abstractions.Forms
{
    public interface IFormAnalysisRule
    {
        IReadOnlyCollection<Finding> Evaluate(ScanAnalysisContext context);
    }
}
