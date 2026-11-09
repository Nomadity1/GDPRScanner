# Known third-party services

This MVP registry contains three services and four domain roots. It uses exact
hostname matches or subdomain matches with a dot boundary. Unknown services keep
their original domain and have null service name/category. No network lookup or
general service classification is performed.

| Domain root (including subdomains) | Name | Category | Provider documentation |
| --- | --- | --- | --- |
| google-analytics.com | Google Analytics | Analytics | [Google Analytics endpoints](https://developers.google.com/analytics/devguides/collection/protocol/ga4/reference) |
| youtube.com | YouTube | Video | [YouTube embedding](https://support.google.com/youtube/answer/171780?hl=en) |
| youtube-nocookie.com | YouTube | Video | [YouTube privacy-enhanced embedding](https://support.google.com/youtube/answer/171780?hl=en) |
| vimeo.com | Vimeo | Video | [Vimeo player embedding](https://developer.vimeo.com/player/sdk/basics) |

Sources checked on 2026-11-09. Categories describe service types; they do not
establish what data an individual request sends, whether tracking occurs, or
whether consent is required. In particular, recognizing youtube-nocookie.com does
not establish that no personal data is processed.

The registry does not map broad Google domains, shared hosting/CDNs or custom
customer domains to a specific product. Add entries only with supporting provider
documentation and tests for valid subdomains and lookalike domains. Domain-level
matching intentionally preserves distinct observed hostnames in the summary.

ThirdPartyDomainAggregator uses this registry only after filtering observations
to their existing ThirdParty classification. The registry never changes party
classification or consent state. ScanWorker builds the summary after assembling
BeforeConsent and the completed Reject/Accept measurements, before analysis rules
run. The summary is available in ScanAnalysisContext. Each scan gets its own
summary; incomplete scenarios contribute no derived domains. Storage and API
exposure follow in a separate task.

## Domain models and counts

KnownService in Domain holds the service name, category and configured domain roots.
For example, YouTube has two roots in one service definition. The registry returns
that definition; a ThirdPartyDomainObservation refers to it when a match exists.
Unknown domains keep KnownService, ServiceName and ServiceCategory null.

Counts are calculated separately for each observed hostname and ConsentState:

- ObservationCount counts the contributing cookie and network observation records.
- RequestCount sums NetworkRequestObservation.OccurrenceCount, preserving repeated requests.
- Cookies increase ObservationCount but never RequestCount.

For example, two cookie observations and one network observation representing ten
requests give ObservationCount=3 and RequestCount=10. The domain is still shown once
in that consent scenario. Raw observations and their counts are unchanged.
