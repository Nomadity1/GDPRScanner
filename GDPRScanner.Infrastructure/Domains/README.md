# Registrable domain lookup

`PublicSuffixDomainResolver` uses Nager.PublicSuffix 3.8.0 and an embedded, unmodified
Public Suffix List snapshot from https://publicsuffix.org/list/public_suffix_list.dat.
The snapshot was retrieved on 2026-10-27; its own VERSION and COMMIT headers identify the data version.
Keep the original Mozilla Public License 2.0 header when updating this file.

Both the ICANN and PRIVATE sections are used. Private suffixes are necessary to keep
different tenants of services such as github.io separate. This lookup describes domain
boundaries, not company ownership, tracking purpose, cookie necessity or GDPR compliance.

Rules load once from the Infrastructure assembly, work offline, and do not need writable
runtime files. To update, download the full UTF-8 list from the official URL above, replace
`public_suffix_list.dat`, retain its header and both sections, run the domain/classifier
tests, review the change and redeploy. Do not update the list during an individual scan.

Unknown suffixes, bare public suffixes, malformed hostnames and IP addresses return null.
The cookie classifier maps missing domain information to Unknown. It expects the main
page's final HTTP(S) URL after redirects; it must not use an iframe URL as the site reference.

BeforeConsent, Reject and Accept cookie collection use the same classifier. Each measurement
compares cookie domains with its own final main-page URL after redirects. Existing cookie
attributes and ConsentState are preserved; this classification does not assess tracking purpose.
