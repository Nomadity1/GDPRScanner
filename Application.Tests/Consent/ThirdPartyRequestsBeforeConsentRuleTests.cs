using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Rules.Consent;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Domain.Enums.Network;
using Xunit;

namespace GDPRScanner.Application.Tests.Rules.Consent;

public sealed class ThirdPartyRequestsBeforeConsentRuleTests
{
    [Fact]
    public void GroupsThirdPartyRequestsAndRetainsAllSupportingObservationIds()
    {
        var first = CreateRequest("metrics.example.net", "script", NetworkPartyType.ThirdParty);
        var second = CreateRequest("METRICS.example.net", "xhr", NetworkPartyType.ThirdParty);
        var third = CreateRequest("cdn.example.org", "image", NetworkPartyType.ThirdParty);

        var finding = Assert.Single(new ThirdPartyRequestsBeforeConsentRule().Evaluate(
            CreateInput(
                first, second, third,
                CreateRequest("example.com", "script", NetworkPartyType.FirstParty),
                CreateRequest("other.example.net", "script", NetworkPartyType.Unknown))));

        Assert.Equal(FindingType.ManualReviewRequired, finding.Type);
        Assert.Contains("2 external domain", finding.Description);
        Assert.Equal<Guid>([first.Id, second.Id, third.Id], finding.SupportingObservationIds);
    }

    [Fact]
    public void DoesNotReportWhenOnlyFirstPartyOrUnknownRequestsAreObservedBeforeConsent()
    {
        var before = CreateInput(
            CreateRequest("example.com", "script", NetworkPartyType.FirstParty),
            CreateRequest("other.example.net", "script", NetworkPartyType.Unknown));

        Assert.Empty(new ThirdPartyRequestsBeforeConsentRule().Evaluate(before));
        Assert.Empty(new ThirdPartyRequestsBeforeConsentRule().Evaluate(CreateInput()));
    }

    private static ConsentAnalysisInput CreateInput(params NetworkRequestObservation[] requests) =>
        new()
        {
            Context = new ScanAnalysisContext(),
            BeforeCookies = [],
            BeforeRequests = requests
        };

    private static NetworkRequestObservation CreateRequest(
        string domain, string resourceType, NetworkPartyType partyType) =>
        new($"https://{domain}/resource", domain, resourceType, ConsentState.BeforeConsent, partyType);
}
