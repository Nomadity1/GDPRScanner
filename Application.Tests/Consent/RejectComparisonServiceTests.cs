using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Models.Consent;
using Xunit;

namespace GDPRScanner.Application.Tests.Consent;

/// <summary>
/// Verifies that BeforeConsent and Reject observations are compared correctly,
/// and that incomplete Reject scenarios are not treated as successful measurements.
/// </summary>
public class RejectComparisonServiceTests
{
    [Fact]
    public void Compare_CompletedReject_ClassifiesCookiesByIdentity()
    {
        // Same cookie identity, but separate observations before and after Reject.
        var remainingBefore = Cookie("necessary", ConsentState.BeforeConsent);
        var remainingAfter = Cookie("necessary", ConsentState.Rejected);

        var removed = Cookie("analytics", ConsentState.BeforeConsent);
        var added = Cookie("consentChoice", ConsentState.Rejected);

        var rejectResult = new RejectScanResult
        {
            Status = RejectScenarioStatus.Completed,
            Cookies = new[] { remainingAfter, added }
        };

        var service = new RejectComparisonService();

        var result = service.Compare(
            new[] { remainingBefore, removed },
            Array.Empty<NetworkRequestObservation>(),
            rejectResult);

        Assert.NotNull(result);

        Assert.Same(added, Assert.Single(result.AddedCookies));
        Assert.Same(removed, Assert.Single(result.RemovedCookies));

        // The evidence for a remaining cookie comes from the Reject measurement.
        Assert.Same(
            remainingAfter,
            Assert.Single(result.RemainingCookies));
    }

    private static CookieObservation Cookie(
        string name,
        ConsentState state,
        string domain = "example.com",
        string path = "/")
    {
        return new CookieObservation(
            name,
            domain,
            path,
            true,
            false,
            "Lax",
            null,
            state);
    }

    [Fact]
    public void Compare_CompletedReject_ClassifiesRequestIdentitiesAndRemovesDuplicates()
    {
        var remainingBefore = Request("https://example.com/shared.js", ConsentState.BeforeConsent);
        var remainingAfter = Request("https://example.com/shared.js", ConsentState.Rejected);
        var removed = Request("https://example.com/before.js", ConsentState.BeforeConsent);
        var added = Request("https://example.com/after.js", ConsentState.Rejected);
        var result = new RejectComparisonService().Compare(
            Array.Empty<CookieObservation>(),
            new[] { remainingBefore, removed, Request(removed.RequestUrl, ConsentState.BeforeConsent) },
            new RejectScanResult
            {
                Status = RejectScenarioStatus.Completed,
                NetworkRequests = new[]
                {
                    remainingAfter, added,
                    Request(added.RequestUrl, ConsentState.Rejected),
                    Request(remainingAfter.RequestUrl, ConsentState.Rejected)
                }
            });

        Assert.NotNull(result);
        Assert.Same(added, Assert.Single(result.AddedRequests));
        Assert.Same(removed, Assert.Single(result.RemovedRequests));
        Assert.Same(remainingAfter, Assert.Single(result.RemainingRequests));
    }

    [Theory]
    [InlineData(RejectScenarioStatus.NotAttempted)]
    [InlineData(RejectScenarioStatus.ControlMissing)]
    [InlineData(RejectScenarioStatus.InteractionFailed)]
    [InlineData(RejectScenarioStatus.ObservationFailed)]
    public void Compare_IncompleteScenario_DoesNotReportObservationsAsRemoved(RejectScenarioStatus status)
    {
        var result = new RejectComparisonService().Compare(
            new[] { Cookie("analytics", ConsentState.BeforeConsent) },
            new[] { Request("https://example.com/analytics.js", ConsentState.BeforeConsent) },
            new RejectScanResult { Status = status });

        Assert.Null(result);
    }

    [Theory]
    [InlineData(".EXAMPLE.COM", "/", "session", true)]
    [InlineData("example.com", "/account", "session", false)]
    [InlineData("other.example.com", "/", "session", false)]
    [InlineData("example.com", "/", "Session", false)]
    [InlineData("example.com", "/Account", "session", false)]
    public void Compare_CookieKey_NormalizesDomainButPreservesNameAndPath(
        string afterDomain, string afterPath, string afterName, bool sameIdentity)
    {
        var before = Cookie("session", ConsentState.BeforeConsent);
        var after = Cookie(afterName, ConsentState.Rejected, afterDomain, afterPath);
        var result = new RejectComparisonService().Compare(
            new[] { before }, Array.Empty<NetworkRequestObservation>(),
            new RejectScanResult { Status = RejectScenarioStatus.Completed, Cookies = new[] { after } });

        Assert.NotNull(result);
        if (sameIdentity)
        {
            Assert.Same(after, Assert.Single(result.RemainingCookies));
            Assert.Empty(result.AddedCookies);
            Assert.Empty(result.RemovedCookies);
        }
        else
        {
            Assert.Empty(result.RemainingCookies);
            Assert.Same(after, Assert.Single(result.AddedCookies));
            Assert.Same(before, Assert.Single(result.RemovedCookies));
        }
    }

    [Theory]
    [InlineData("https://example.com/event?id=2", "script")]
    [InlineData("https://example.com/event?id=1", "image")]
    public void Compare_RequestKey_PreservesQueryParametersAndResourceType(string afterUrl, string afterType)
    {
        var before = Request("https://example.com/event?id=1", ConsentState.BeforeConsent);
        var after = Request(afterUrl, ConsentState.Rejected, afterType);
        var result = new RejectComparisonService().Compare(
            Array.Empty<CookieObservation>(), new[] { before },
            new RejectScanResult { Status = RejectScenarioStatus.Completed, NetworkRequests = new[] { after } });

        Assert.NotNull(result);
        Assert.Same(after, Assert.Single(result.AddedRequests));
        Assert.Same(before, Assert.Single(result.RemovedRequests));
        Assert.Empty(result.RemainingRequests);
    }

    [Fact]
    public void Compare_CompletedEmptyMeasurements_ReturnsEmptyComparisonInsteadOfNull()
    {
        var result = new RejectComparisonService().Compare(
            Array.Empty<CookieObservation>(), Array.Empty<NetworkRequestObservation>(),
            new RejectScanResult { Status = RejectScenarioStatus.Completed });

        Assert.NotNull(result);
        Assert.Empty(result.AddedCookies);
        Assert.Empty(result.RemovedCookies);
        Assert.Empty(result.RemainingCookies);
        Assert.Empty(result.AddedRequests);
        Assert.Empty(result.RemovedRequests);
        Assert.Empty(result.RemainingRequests);
    }

    [Fact]
    public void Compare_CompletedRejectWithNoObservations_ReportsInitialIdentitiesOnlyBefore()
    {
        var cookie = Cookie("analytics", ConsentState.BeforeConsent);
        var request = Request("https://example.com/analytics.js", ConsentState.BeforeConsent);
        var result = new RejectComparisonService().Compare(
            new[] { cookie }, new[] { request },
            new RejectScanResult { Status = RejectScenarioStatus.Completed });

        Assert.NotNull(result);
        Assert.Same(cookie, Assert.Single(result.RemovedCookies));
        Assert.Same(request, Assert.Single(result.RemovedRequests));
        Assert.Empty(result.AddedCookies);
        Assert.Empty(result.RemainingCookies);
        Assert.Empty(result.AddedRequests);
        Assert.Empty(result.RemainingRequests);
    }

    private static NetworkRequestObservation Request(
        string url, ConsentState state, string resourceType = "script") =>
        new(url, new Uri(url).Host, resourceType, state);
}
