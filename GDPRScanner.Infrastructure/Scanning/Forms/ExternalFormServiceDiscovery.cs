using GDPRScanner.Domain.Entities.Forms;
using Microsoft.Playwright;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Infrastructure.Scanning.Forms;

internal sealed record ExternalFormFrame(IFrame? Frame, string Key, string? TargetUrl, string? Label,
    string? ProviderName, ExternalFormPurpose Purpose, string? PurposeSource);

// Reads already-present links and frames. It never clicks controls or navigates to an external target.
internal static class ExternalFormServiceDiscovery
{
    internal const int MaxReadableFrames = 4;

    internal static async Task<IReadOnlyList<ExternalFormFrame>> FramesAsync(IPage page, string sourceUrl, CancellationToken token)
    {
        var found = new List<ExternalFormFrame>();
        var frames = page.Frames.Where(frame => frame != page.MainFrame).Take(32).ToArray();
        foreach (var frame in frames)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                await using var element = await frame.FrameElementAsync().WaitAsync(token);
                var metadata = await element.EvaluateAsync<FrameMetadata>(
                    """
                    element => ({
                        Src: element.getAttribute('data-src') || element.getAttribute('src'),
                        Label: element.getAttribute('title') || element.getAttribute('aria-label') || element.getAttribute('name')
                    })
                    """).WaitAsync(token);
                var target = ExternalFormServiceSignals.HttpUrl(metadata.Src, sourceUrl);
                var loaded = ExternalFormServiceSignals.HttpUrl(frame.Url, sourceUrl);
                var signal = ExternalFormServiceSignals.Identify(target ?? loaded, metadata.Label, embedded: true);
                if (signal is null) continue;
                var index = page.Frames.ToList().IndexOf(frame);
                found.Add(new ExternalFormFrame(frame, "frame-" + index, target?.AbsoluteUri ?? loaded?.AbsoluteUri,
                    metadata.Label, signal.ProviderName, signal.Purpose, signal.PurposeSource));
            }
            catch (PlaywrightException)
            {
                // A detached third-party frame must not discard the rest of the page observations.
                token.ThrowIfCancellationRequested();
            }
        }

        // Lazy frames may have no usable browsing context yet.
        var declared = await page.Locator("iframe").EvaluateAllAsync<FrameMetadata[]>(
            """
            elements => elements.map(element => ({
                Src: element.getAttribute('data-src') || element.getAttribute('src'),
                Label: element.getAttribute('title') || element.getAttribute('aria-label') || element.getAttribute('name')
            }))
            """).WaitAsync(token);
        foreach (var metadata in declared.Take(32))
        {
            var target = ExternalFormServiceSignals.HttpUrl(metadata.Src, sourceUrl);
            var signal = ExternalFormServiceSignals.Identify(target, metadata.Label, embedded: true);
            if (signal is null) continue;
            if (found.Any(frame => frame.TargetUrl == target?.AbsoluteUri && frame.Label == metadata.Label)) continue;
            found.Add(new ExternalFormFrame(null, "unloaded-" + found.Count, target?.AbsoluteUri, metadata.Label,
                signal.ProviderName, signal.Purpose, signal.PurposeSource));
        }
        return found;
    }

    internal static async Task<IReadOnlyList<BookingObservation>> ObserveAsync(
        Guid scanId, IPage page, string sourceUrl, IReadOnlyList<FormObservation> forms, CancellationToken token)
    {
        var result = new List<BookingObservation>();
        var candidates = await page.Locator("a[href],button,[role='button'],input[type='button'],[data-glf-cuid][data-glf-ruid]").EvaluateAllAsync<LinkMetadata[]>(
            """
            elements => elements.filter(element => {
                if (element.closest('[hidden],[aria-hidden="true"]')) return false;
                const standardControl = element.matches("a[href],button,[role='button'],input[type='button']");
                const foodWidget = !!element.getAttribute('data-glf-cuid')?.trim()
                    && !!element.getAttribute('data-glf-ruid')?.trim();
                if (!standardControl && !foodWidget) return false;
                if (element.checkVisibility && !element.checkVisibility({opacityProperty:true,visibilityProperty:true})) return false;
                return element.tagName === 'A' || !element.closest('form');
            }).slice(0,1000).map(element => {
                const targetSource = ['data-booking-url','data-order-url','data-form-url','data-href','data-url','href'].find(name => element.getAttribute(name));
                const controlId = (element.getAttribute('aria-controls') || element.getAttribute('data-bs-target')
                    || element.getAttribute('data-target') || '').replace(/^#/, '');
                const controlled = controlId && document.getElementById(controlId);
                const opensForm = element.getAttribute('aria-haspopup') === 'dialog'
                    || element.getAttribute('data-bs-toggle') === 'modal'
                    || (controlled && (controlled.matches('dialog,[role="dialog"],[aria-modal="true"]') || controlled.querySelector('form')));
                const disclosure = !opensForm && (element.hasAttribute('aria-expanded')
                    || element.closest('summary,[itemtype*="Question"]')
                    || (element.tagName === 'BUTTON' && element.closest('[itemtype*="FAQPage"],.faq,[data-faq]')));
                return {
                    IsLink: element.tagName === 'A', IsDisclosure: !!disclosure,
                    IsFoodOrderingWidget: !!element.getAttribute('data-glf-cuid')?.trim()
                        && !!element.getAttribute('data-glf-ruid')?.trim(),
                    ElementTag: element.tagName.toLowerCase(), ElementRole: element.getAttribute('role'),
                    TargetSource: targetSource, Href: targetSource ? element.getAttribute(targetSource) : null,
                    Label: (element.getAttribute('aria-label') || element.innerText || element.getAttribute('title')
                        || element.getAttribute('value') || [...element.querySelectorAll('img[alt]')].map(img => img.alt).join(' '))
                        .replace(/\s+/g,' ').trim().slice(0,160)
                };
            })
            """).WaitAsync(token);
        foreach (var candidate in candidates)
        {
            if (candidate.IsDisclosure) continue;
            var opensWidget = string.IsNullOrWhiteSpace(candidate.Href) || candidate.Href.Trim() == "#"
                || candidate.Href.Trim().StartsWith("javascript:", StringComparison.OrdinalIgnoreCase);
            var target = opensWidget ? null : ExternalFormServiceSignals.HttpUrl(candidate.Href, sourceUrl);
            if (candidate.IsLink && target is null && !opensWidget) continue;
            var signal = ExternalFormServiceSignals.Identify(target, candidate.Label,
                foodOrderingWidget: candidate.IsFoodOrderingWidget);
            if (signal is null) continue;
            result.Add(new BookingObservation
            {
                ScanId = scanId, SourcePageUrl = sourceUrl, SourcePageUrls = [sourceUrl],
                Kind = target is null ? "Control" : "Link", Label = candidate.Label,
                ElementTag = candidate.ElementTag, ElementRole = candidate.ElementRole, TargetSource = candidate.TargetSource,
                TargetUrl = target?.AbsoluteUri, ProviderName = signal.ProviderName,
                Purpose = signal.Purpose, PurposeSource = signal.PurposeSource,
                IsExternal = target is not null && ExternalFormServiceSignals.IsExternal(target, sourceUrl),
                InspectionStatus = target is null ? "InteractionRequired" : "LinkOnly"
            });
        }
        foreach (var frame in await FramesAsync(page, sourceUrl, token))
        {
            var related = forms.Where(form => form.IsEmbedded && (form.FrameKey == frame.Key
                || (frame.Frame?.Url is { } loadedUrl && loadedUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) && form.FrameUrl == loadedUrl))).Select(form => form.FormId).ToArray();
            var target = ExternalFormServiceSignals.HttpUrl(frame.TargetUrl, sourceUrl);
            result.Add(new BookingObservation
            {
                ScanId = scanId, SourcePageUrl = sourceUrl, SourcePageUrls = [sourceUrl], Kind = "Embedded",
                ElementTag = "iframe", TargetSource = "frame",
                TargetUrl = target?.AbsoluteUri, Label = frame.Label, ProviderName = frame.ProviderName,
                Purpose = frame.Purpose, PurposeSource = frame.PurposeSource,
                IsExternal = target is not null && ExternalFormServiceSignals.IsExternal(target, sourceUrl),
                RelatedFormIds = related,
                InspectionStatus = forms.Any(form => related.Contains(form.FormId) && form.FieldObservations.Count > 0) ? "FieldsRead"
                    : frame.Frame is null || frame.Frame.IsDetached || frame.Frame.Url == "about:blank" ? "Unavailable" : "NoFieldsRead"
            });
        }
        return Merge(result);
    }

    internal static IReadOnlyList<BookingObservation> Merge(IEnumerable<BookingObservation> observations) =>
        observations.GroupBy(item => item.Kind + "|" + (item.TargetUrl ?? item.SourcePageUrl)
                + "|" + item.Label + "|" + item.ElementTag + "|" + item.ElementRole + "|" + item.TargetSource + "|" + item.Purpose, StringComparer.Ordinal)
            .Select(group => group.First() with
            {
                SourcePageUrls = group.SelectMany(item => item.SourcePageUrls.Count > 0 ? item.SourcePageUrls : [item.SourcePageUrl]).Distinct().ToArray(),
                RelatedFormIds = group.SelectMany(item => item.RelatedFormIds).Distinct().ToArray(),
                InspectionStatus = group.Any(item => item.InspectionStatus == "FieldsRead") ? "FieldsRead" : group.First().InspectionStatus
            }).ToArray();

    private sealed class FrameMetadata
    {
        public string? Src { get; set; }
        public string? Label { get; set; }
    }
    private sealed class LinkMetadata
    {
        public bool IsLink { get; set; }
        public bool IsDisclosure { get; set; }
        public bool IsFoodOrderingWidget { get; set; }
        public string? ElementTag { get; set; }
        public string? ElementRole { get; set; }
        public string? TargetSource { get; set; }
        public string? Href { get; set; }
        public string? Label { get; set; }
    }
}
