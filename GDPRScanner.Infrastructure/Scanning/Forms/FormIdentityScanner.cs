using System.Text.RegularExpressions;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Enums.Forms;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Forms;

// Adds descriptive metadata without changing field categories or submitting any form.
internal static class FormIdentityScanner
{
    private static readonly (string Purpose, Regex Terms)[] PurposeTerms =
    [
        ("Contact", Terms(@"^\s*contact\s*$|\bcontact\s+(?:us|form)\b|\bget in touch\b|\bsend\s+(?:us\s+)?(?:a\s+)?(?:message|enquiry|inquiry)\b|\bkontakt(?:formulär|form)?\b|\bkontakta\b|\bskriv till oss\b|\bskicka\s+(?:ett\s+)?(?:meddelande|fråga)\b")),
        ("Newsletter", Terms(@"\b(?:nyhetsbrev|newsletter|subscribe|prenumerera|prenumeration)\b")),
        ("Booking", Terms(@"\b(?:bokningsformulär|bokning|boka|booking|reservation)\b|\bbook\s+(?:an?\s+)?(?:appointment|table|room|visit)\b")),
        ("Ordering", Terms(@"\b(?:beställ(?:a|ning)?\s+(?:mat|pizza|takeaway)|matbeställning|order(?:ing)?\s+(?:food|pizza|take[ -]?away)|food\s+order(?:ing)?)\b")),
        ("Search", Terms(@"\b(?:sök|sökning|sökformulär|search)\b"))
    ];

    private static Regex Terms(string pattern) =>
        new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    internal static async Task ObserveAsync(
        ILocator form, FormObservation observation, CancellationToken cancellationToken, string? configuredName = null, string? documentUrl = null)
    {
        var sourceDocument = documentUrl ?? observation.SourcePageUrl;
        var snapshot = await form.EvaluateAsync<Snapshot>(
            """
            (form, context) => {
                const pageUrl = context.PageUrl;
                const normalize = text => (text || '').replace(/\s+/g, ' ').trim().slice(0, 160);
                const visible = element => !element.closest('[hidden], [aria-hidden="true"], template, script, style, noscript')
                    && (element.checkVisibility
                        ? element.checkVisibility({ opacityProperty: true, visibilityProperty: true })
                        : element.getClientRects().length > 0 && getComputedStyle(element).visibility !== 'hidden');
                const headingSelector = 'h1,h2,h3,h4,h5,h6,[role="heading"]';
                const own = element => !element.closest('form') || element.closest('form') === form;
                let name = null;
                let nameSource = null;
                const labelIds = (form.getAttribute('aria-labelledby') || '').trim().split(/\s+/);
                const labels = labelIds.map(id => document.getElementById(id))
                    .filter(element => element && own(element)
                        && !element.matches('input,textarea,select,button,form')
                        && !element.querySelector('input,textarea,select,form'));
                const labelledBy = normalize(labels.map(element => element.textContent).join(' '));
                if (labelledBy) { name = labelledBy; nameSource = 'AriaLabelledBy'; }
                if (!name) {
                    const label = normalize(form.getAttribute('aria-label'));
                    if (label) { name = label; nameSource = 'AriaLabel'; }
                }
                if (!name) {
                    const heading = [...form.querySelectorAll(headingSelector)]
                        .find(element => own(element) && visible(element) && normalize(element.innerText));
                    if (heading) { name = normalize(heading.innerText); nameSource = 'FormHeading'; }
                }
                if (!name) {
                    // Only preceding headings in a small, single-form container.
                    // Stop at global landmarks rather than borrowing a page/footer heading.
                    let current = form;
                    for (let depth = 0; depth < 8 && !name; depth++) {
                        const parent = current.parentElement;
                        if (!parent || parent.matches('body,html,main,header,footer,nav')
                            || parent.querySelectorAll('form').length !== 1) break;
                        let sibling = current.previousElementSibling;
                        for (let distance = 0; sibling && distance < 3; distance++, sibling = sibling.previousElementSibling) {
                            if (sibling.matches('form') || sibling.querySelector('form,input,textarea,select')) break;
                            const headings = sibling.matches(headingSelector) ? [sibling]
                                : [...sibling.querySelectorAll(headingSelector)].filter(visible);
                            if (headings.length === 1 && visible(headings[0]) && normalize(headings[0].innerText)) {
                                name = normalize(headings[0].innerText); nameSource = 'NearbyHeading'; break;
                            }
                        }
                        current = parent;
                    }
                }
                if (!name && context.ConfiguredName) {
                    name = normalize(context.ConfiguredName); nameSource = 'FormConfiguration';
                }
                const buttons = [...form.querySelectorAll('button:not([type="reset"]),input[type="submit"],input[type="image"],[role="button"]')]
                    .filter(element => own(element) && visible(element))
                    .map(element => normalize(element.getAttribute('aria-label')
                        || (element.tagName === 'INPUT' ? element.value || element.alt : element.innerText)))
                    .filter(Boolean);

                const links = [];
                const pageLinks = [];
                const base = new URL(pageUrl);
                const singleForm = document.querySelectorAll('form').length === 1;
                for (const link of document.querySelectorAll('a[href]')) {
                    if (!visible(link) || !own(link)) continue;
                    let url;
                    try { url = new URL(link.getAttribute('href'), pageUrl); } catch { continue; }
                    if (url.origin !== base.origin || url.pathname !== base.pathname || url.search !== base.search) continue;
                    const label = normalize(link.innerText || link.getAttribute('aria-label'));
                    if (!label) continue;
                    if (url.hash) {
                        let target;
                        try { target = document.getElementById(decodeURIComponent(url.hash.slice(1))); } catch { continue; }
                        if (target && (target === form || form.contains(target))) links.push(label);
                    } else if (singleForm) pageLinks.push(label);
                }
                return {
                    Name: name, NameSource: nameSource, Buttons: buttons,
                    Links: links, PageLinks: pageLinks, SingleForm: singleForm
                };
            }
            """, new { PageUrl = sourceDocument, ConfiguredName = configuredName }).WaitAsync(cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        var levels = new List<(string Source, IEnumerable<Hint> Hints)>
        {
            ("Name", TextHints(snapshot.Name is null ? [] : [snapshot.Name])),
            ("Button", TextHints(snapshot.Buttons)),
            ("FieldPattern", FieldHints(observation)),
            ("FormLink", TextHints(snapshot.Links)),
            ("PageLink", TextHints(snapshot.PageLinks)),
            ("PageUrl", TextHints(snapshot.SingleForm ? UrlHints(sourceDocument) : []))
        };
        foreach (var (source, values) in levels)
        {
            var matches = values.ToArray();
            var purposes = matches.SelectMany(value => value.Purposes).Distinct().ToArray();
            if (purposes.Length > 1)
            {
                observation.Identification = new FormIdentification
                {
                    Name = snapshot.Name, NameSource = snapshot.NameSource,
                    PurposeSource = "ConflictingEvidence",
                    Evidence = string.Join(" | ", matches.Select(value => value.Evidence))
                };
                return;
            }
            if (purposes.Length == 1)
            {
                observation.Identification = new FormIdentification
                {
                    Name = snapshot.Name, NameSource = snapshot.NameSource,
                    Purpose = purposes[0], PurposeSource = source,
                    Evidence = matches.First(value => value.Purposes.Contains(purposes[0])).Evidence
                };
                return;
            }
        }
        observation.Identification = snapshot.Name is null ? null : new FormIdentification
        {
            Name = snapshot.Name, NameSource = snapshot.NameSource
        };
    }

    internal static void ApplyNavigationHints(IReadOnlyList<FormObservation> observations, IEnumerable<string> labels)
    {
        var forms = observations.Where(form => !form.IsStandalone).ToArray();
        if (forms.Length != 1) return;
        var form = forms[0];
        var identity = form.Identification;
        if (identity?.PurposeSource is not (null or "PageUrl" or "PageLink")) return;
        var hints = TextHints(labels).ToArray();
        var purposes = hints.SelectMany(hint => hint.Purposes).Distinct().ToArray();
        if (purposes.Length == 0) return;
        form.Identification = (identity ?? new FormIdentification()) with
        {
            Purpose = purposes.Length == 1 ? purposes[0] : null,
            PurposeSource = purposes.Length == 1 ? "NavigationLink" : "ConflictingEvidence",
            Evidence = purposes.Length == 1
                ? hints.First(hint => hint.Purposes.Contains(purposes[0])).Evidence
                : string.Join(" | ", hints.Select(hint => hint.Evidence))
        };
    }

    private static string[] MatchPurposes(string text) =>
        PurposeTerms.Where(item => item.Terms.IsMatch(text)).Select(item => item.Purpose).ToArray();

    private sealed record Hint(string[] Purposes, string Evidence);

    private static IEnumerable<Hint> TextHints(IEnumerable<string> values) =>
        values.Select(value => new Hint(MatchPurposes(value), value));

    private static IEnumerable<Hint> FieldHints(FormObservation observation)
    {
        var fields = observation.FieldObservations
            .Where(field => !string.Equals(field.FieldType, "hidden", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (fields.Length == 1 && string.Equals(fields[0].FieldType, "search", StringComparison.OrdinalIgnoreCase))
            return [new Hint(["Search"], "type=search")];
        var message = fields.FirstOrDefault(field =>
            string.Equals(field.FieldType, "textarea", StringComparison.OrdinalIgnoreCase)
            && Regex.IsMatch($"{field.Label} {field.FieldName}".Replace('_', ' ').Replace('-', ' '),
                @"\b(?:message|meddelande|enquiry|inquiry|fråga)\b", RegexOptions.IgnoreCase));
        if (fields.Any(field => field.Category == FormFieldCategory.Email) && message is not null
            && !fields.Any(field => field.FieldType is "file" or "password"))
        {
            var label = message.Label ?? message.FieldName ?? string.Empty;
            return [new Hint(["Contact"], $"email + textarea ({label[..Math.Min(label.Length, 160)]})")];
        }
        return [];
    }

    private static IEnumerable<string> UrlHints(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return [];
        // Ignore query strings and hosts: neither identifies a specific form's function.
        return uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(Uri.UnescapeDataString).Select(segment => segment.Replace('-', ' ').Replace('_', ' '));
    }

    private sealed class Snapshot
    {
        public string? Name { get; set; }
        public string? NameSource { get; set; }
        public string[] Buttons { get; set; } = [];
        public string[] Links { get; set; } = [];
        public string[] PageLinks { get; set; } = [];
        public bool SingleForm { get; set; }
    }
}
