# Network request collection

BeforeConsent listens to the main page's Request event from before the initial navigation
until baseline capture. Reject and Accept listen from just before the consent click until
their existing two-second observation window finishes. They use independent browser contexts.
Requests from the page's frames are included; unrelated pages/popups are not observed.
Requests after the window are not guaranteed to be included. Browser events describe observed
requests, not proof of successful delivery, tracking, or consent compliance.

Classification runs when the captured requests are materialized, using each scenario's final
main-page URL from BrowserRequestGuard, including redirects followed by that guard. The frame
or request URL never replaces the main-page reference. The shared domain classifier returns
Unknown for unsupported or non-registrable domains. URLs without a hostname are omitted because
NetworkRequestObservation requires a domain. URL, hostname, resource type and ConsentState
are preserved. Each captured request currently has OccurrenceCount = 1; no deduplication occurs.
