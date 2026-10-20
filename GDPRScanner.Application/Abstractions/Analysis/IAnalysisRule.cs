using GDPRScanner.Domain.Entities.Scanning;
using System;
using System.Collections.Generic;
using System.Text;
using GDPRScanner.Domain.Entities.Findings;

namespace GDPRScanner.Application.Abstractions.Analysis
{
    // Interface for analysis rules that evaluate scan analysis context and return findings
    public interface IAnalysisRule
    {
        // Unique identifier for the analysis rule
        string RuleId { get; }

        // Evaluate the scan analysis context and return a collection of findings
        IEnumerable<Finding> Evaluate(
            ScanAnalysisContext context);
    }
}
