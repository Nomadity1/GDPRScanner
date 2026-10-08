using GDPRScanner.Domain.Entities;
using GDPRScanner.Infrastructure.Storage;
using Xunit;

namespace GDPRScanner.Infrastructure.Tests;

public class InMemoryPrivacyPolicyStoreTests
{
    [Fact]
    public void Get_WhenPolicyWasSaved_ReturnsItsContent()
    {
        var store = new InMemoryPrivacyPolicyStore();
        var scanId = Guid.NewGuid();
        var observationId = Guid.NewGuid();

        var policy = new PrivacyPolicy
        {
            ObservationId = observationId,
            FinalUrl = "https://example.com/privacy",
            PageTitle = "Privacy policy",
            Text = "Information about personal data."
        };

        // Save content for a specific scan.
        store.Save(new PrivacyPolicyResult
        {
            Observation = new PrivacyPolicyObservation { Id = observationId, ScanId = scanId },
            Content = policy
        });

        var result = store.Get(scanId)?.Content;

        // Verify that the stored content can be retrieved.
        Assert.NotNull(result);
        Assert.Equal(observationId, result.ObservationId);
        Assert.Equal(policy.FinalUrl, result.FinalUrl);
        Assert.Equal(policy.PageTitle, result.PageTitle);
        Assert.Equal(policy.Text, result.Text);

        // Content must not be returned for another scan.
        Assert.Null(store.Get(Guid.NewGuid()));
    }


    [Fact]
    public void Save_WhenScanAlreadyHasPolicy_ReplacesItsContent()
    {
        var store = new InMemoryPrivacyPolicyStore();
        var scanId = Guid.NewGuid();
        var observationId = Guid.NewGuid();

        store.Save(new PrivacyPolicyResult
        {
        Observation = new PrivacyPolicyObservation { Id = observationId, ScanId = scanId },
        Content = new PrivacyPolicy
        {
            ObservationId = observationId,
            FinalUrl = "https://example.com/privacy",
            PageTitle = "Old title",
            Text = "Old content."
        }});

        // Save updated content for the same scan.
        store.Save(new PrivacyPolicyResult
        {
        Observation = new PrivacyPolicyObservation { Id = observationId, ScanId = scanId },
        Content = new PrivacyPolicy
        {
            ObservationId = observationId,
            FinalUrl = "https://example.com/privacy",
            PageTitle = "Updated title",
            Text = "Updated content."
        }});

        var result = store.Get(scanId)?.Content;

        Assert.NotNull(result);
        Assert.Equal("Updated title", result.PageTitle);
        Assert.Equal("Updated content.", result.Text);
    }
}
