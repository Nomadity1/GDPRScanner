using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;

namespace GDPRScanner.Application.Tests.Cookies;

public class CookieObservationTests
{
    [Theory]
    [InlineData(ConsentState.BeforeConsent)]
    [InlineData(ConsentState.Rejected)]
    [InlineData(ConsentState.Accepted)]
    public void ExistingCallers_DefaultToUnknownParty_WithoutChangingConsentState(ConsentState consentState)
    {
        // An apparently matching domain alone must not invent a classification in the model.
        var cookie = new CookieObservation("session", ".example.com", "/", true, true, "Lax", null, consentState);

        Assert.Equal(CookiePartyType.Unknown, cookie.PartyType);
        Assert.Equal(consentState, cookie.ConsentState);
        Assert.Null(cookie.ExpiresAtUtc);
    }

    [Theory]
    [InlineData(CookiePartyType.Unknown)]
    [InlineData(CookiePartyType.FirstParty)]
    [InlineData(CookiePartyType.ThirdParty)]
    public void SuppliedPartyType_IsStored_WithoutChangingCookieAttributes(CookiePartyType partyType)
    {
        var expires = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var cookie = new CookieObservation("analytics", ".example.com", "/account", true, false,
            "None", expires, ConsentState.Accepted, partyType);

        Assert.Equal(partyType, cookie.PartyType);
        Assert.Equal("analytics", cookie.Name);
        Assert.Equal(".example.com", cookie.Domain);
        Assert.Equal("/account", cookie.Path);
        Assert.True(cookie.Secure);
        Assert.False(cookie.HttpOnly);
        Assert.Equal("None", cookie.SameSite);
        Assert.Equal(expires, cookie.ExpiresAtUtc);
        Assert.Equal(ConsentState.Accepted, cookie.ConsentState);
    }
}
