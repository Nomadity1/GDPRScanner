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
are preserved.

Repeated requests with exactly the same URL and resource type are represented by one observation
within a measurement. OccurrenceCount records how many request events it represents; summing
OccurrenceCount gives the total captured request count. Counts are accumulated during collection
so identical repeats do not require one retained record each. A snapshot is independent of later events.
Different URL paths, query strings, casing and resource types remain separate. No URL rewriting,
query removal or domain-only grouping is performed. Different consent scenarios have independent
observers and counts. Consent comparisons continue to compare URL/resource identity, not frequency;
their cookie/network matching rules are unchanged.

## Result and analysis flow

WebsiteScanResult retains the BeforeConsent observations separately from RejectResult and
AcceptResult. ScanWorker passes the original observations into ScanAnalysisContext and the
consent rules; only completed scenario measurements are included as after-consent context evidence.
An unsuccessful scenario remains retrievable with its status, without a fabricated comparison.
The baseline network store contains BeforeConsent only; Reject and Accept have their own stores.
These stores snapshot the collections while retaining the original observation objects, including
ID, URL, resource type, ConsentState, PartyType and OccurrenceCount.

Consent comparisons keep the after-scenario observation for RemainingRequests and AddedRequests,
and the baseline observation for RemovedRequests. A different count or party classification does
not create a new request identity. Counts describe the observation's own measurement window;
they are not combined across consent states.
