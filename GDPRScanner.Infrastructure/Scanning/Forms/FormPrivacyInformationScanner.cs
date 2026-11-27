using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.PrivacyPolicies;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Forms;

// Read-only DOM observations. A page-wide privacy link does not establish a form association.
internal static class FormPrivacyInformationScanner
{
    internal static async Task ObserveAsync(
        ILocator form, FormObservation observation, CancellationToken cancellationToken)
    {
        var snapshot = await form.EvaluateAsync<Snapshot>(
            """
            form => {
                const normalize = text => (text || '').replace(/\s+/g, ' ').trim();
                const privacyTerms = /\bprivacy\b|\bdata protection\b|\bpersonal data\b|integritetspolicy|integritetsinformation|integritetsmeddelande|personuppgift|dataskydd/i;
                const hasPrivacyContent = text => privacyTerms.test(text)
                    || (/(?:dina|dessa|personliga)\s+uppgifter/i.test(text)
                        && /\b(?:använda|använder|behandla|behandlar|spara|sparar|lagra|lagrar|kommunikation)\b/i.test(text))
                    || (/\byour\s+(?:data|information|details)\b/i.test(text)
                        && /\b(?:use|used|using|process|processing|store|stored|retain|share|communication)\b/i.test(text));
                const visible = element => {
                    if (element.closest('[hidden], [aria-hidden="true"], template, script, style, noscript')) return false;
                    if (element.checkVisibility) {
                        return element.checkVisibility({ opacityProperty: true, visibilityProperty: true });
                    }
                    return element.getClientRects().length > 0
                        && getComputedStyle(element).visibility !== 'hidden';
                };
                const belongsToAnotherForm = element => {
                    const owner = element.closest('form');
                    return owner && owner !== form;
                };
                const inspect = root => {
                    let link = null;
                    let text = null;
                    const links = [...root.querySelectorAll('a[href]')];
                    if (root.matches('a[href]')) links.unshift(root);
                    for (const element of links) {
                        if (!visible(element) || belongsToAnotherForm(element)) continue;
                        let url;
                        try { url = new URL(element.getAttribute('href'), document.baseURI); }
                        catch { continue; }
                        if (!['http:', 'https:'].includes(url.protocol)) continue;
                        const label = normalize(element.innerText || element.getAttribute('aria-label'));
                        if (privacyTerms.test(label + ' ' + url.pathname + ' ' + url.hash)) {
                            link = { Url: url.href, Text: label || url.pathname };
                            break;
                        }
                    }

                    const blocks = [...root.querySelectorAll('p,small,label,[role="note"],.description')];
                    if (root.matches('p,small,label,[role="note"],.description')) blocks.unshift(root);
                    for (const element of blocks) {
                        if (!visible(element) || belongsToAnotherForm(element)
                            || element.querySelector('form,textarea,select,script,style')) continue;
                        const pieces = [];
                        const blockWalker = document.createTreeWalker(element, NodeFilter.SHOW_TEXT);
                        while (blockWalker.nextNode()) {
                            const node = blockWalker.currentNode;
                            const parent = node.parentElement;
                            if (!parent || belongsToAnotherForm(parent) || !visible(parent)
                                || parent.closest('a,button,textarea,select,script,style,template,noscript')) continue;
                            pieces.push(node.textContent);
                        }
                        const content = normalize(pieces.join(' '));
                        if (hasPrivacyContent(content)) { text = content.slice(0, 320); break; }
                    }
                    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
                    while (!text && walker.nextNode()) {
                        const node = walker.currentNode;
                        const element = node.parentElement;
                        if (!element || belongsToAnotherForm(element)
                            || element.closest('a, button, input, textarea, select, script, style, template, noscript')
                            || !visible(element)) continue;
                        const content = normalize(node.textContent);
                        if (hasPrivacyContent(content)) {
                            text = content.slice(0, 320);
                            break;
                        }
                    }
                    return { link, text };
                };
                const associated = [inspect(form)];

                // Explicit accessible descriptions can connect information outside the form.
                const describedElements = [form, ...form.querySelectorAll('[aria-describedby], [aria-details]')];
                const seen = new Set();
                for (const element of describedElements) {
                    const ids = normalize((element.getAttribute('aria-describedby') || '') + ' '
                        + (element.getAttribute('aria-details') || '')).split(' ');
                    for (const id of ids) {
                        if (!id || seen.has(id)) continue;
                        seen.add(id);
                        const target = document.getElementById(id);
                        if (target && visible(target) && !belongsToAnotherForm(target)) associated.push(inspect(target));
                    }
                }
                const link = associated.find(candidate => candidate.link)?.link;
                const text = associated.find(candidate => candidate.text)?.text;
                if (link || text) {
                    return {
                        PrivacyLinkFound: !!link,
                        PrivacyTextFound: !!text,
                        AssociationIsUnclear: false,
                        Url: link?.Url || null,
                        Excerpt: text || link.Text
                    };
                }

                // Elsewhere on the page is only evidence of an unclear association.
                // Information belonging to a different form is excluded.
                const elsewhere = inspect(document.body);
                return {
                    PrivacyLinkFound: false,
                    PrivacyTextFound: false,
                    AssociationIsUnclear: !!(elsewhere.link || elsewhere.text),
                    Url: elsewhere.link?.Url || null,
                    Excerpt: elsewhere.text || elsewhere.link?.Text || null
                };
            }
            """).WaitAsync(cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        observation.PrivacyLinkFound = snapshot.PrivacyLinkFound;
        observation.PrivacyTextFound = snapshot.PrivacyTextFound;
        observation.AssociationIsUnclear = snapshot.AssociationIsUnclear;
        observation.PrivacyInformationExcerpt = snapshot.Excerpt;
        if (snapshot.Url is not null)
        {
            observation.PrivacyInformation = new PrivacyPolicyObservation(
                PolicyDetectionStatus.Found, searchCompleted: true, policyUrl: snapshot.Url)
            {
                ScanId = observation.ScanId,
                SourcePageUrl = observation.SourcePageUrl,
                MatchedLinkText = snapshot.Excerpt
            };
        }
        observation.PrivacyInformationCheckCompleted = true;
    }

    private sealed class Snapshot
    {
        public bool PrivacyLinkFound { get; set; }
        public bool PrivacyTextFound { get; set; }
        public bool AssociationIsUnclear { get; set; }
        public string? Url { get; set; }
        public string? Excerpt { get; set; }
    }
}
