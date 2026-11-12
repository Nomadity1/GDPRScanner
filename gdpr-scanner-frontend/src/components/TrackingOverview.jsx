import { useEffect, useState } from "react";
import { getAcceptResult, getCookieObservations, getNetworkObservations, getRejectResult } from "../api/scanApi";
import AcceptResult from "./AcceptResult";
import ConsentFindings from "./ConsentFindings";
import ConsentResultLoader from "./ConsentResultLoader";
import CookieInformationOverview from "./CookieInformationOverview";
import CookieDetails from "./CookieDetails";
import NetworkObservations from "./NetworkObservations";
import RejectResult from "./RejectResult";
import ThirdPartyOverviewLoader from "./ThirdPartyOverviewLoader";
import "./TrackingOverview.css";

const scenarios = [
  ["before", "Before the visitor chose"],
  ["reject", "After the visitor said no"],
  ["accept", "After the visitor said yes"],
];

function cookieList(value) {
  return Array.isArray(value) ? value : null;
}

function formatCookies(count) {
  return count === 1 ? "1 cookie" : count + " cookies";
}

function groupExternalRequests(requests) {
  const domains = new Map();
  for (const request of requests ?? []) {
    if (request.partyType !== "ThirdParty" || !request.domain) continue;
    const name = request.domain.toLowerCase();
    if (!domains.has(name)) domains.set(name, { name, assessments: new Map(), reviewFirst: false });

    const domain = domains.get(name);
    const assessment = request.assessment;
    if (!assessment) continue;

    // Group repeated routes without exposing query parameters in the summary.
    const key = JSON.stringify([assessment.kind, assessment.path, assessment.reason]);
    domain.assessments.set(key, assessment);
    domain.reviewFirst ||= assessment.reviewFirst === true;
  }
  return [...domains.values()].sort((a, b) =>
    Number(b.reviewFirst) - Number(a.reviewFirst) || a.name.localeCompare(b.name));
}

function TrackingSummary({ cookies, requests, reject, accept, bannerFinding }) {
  const rejectComparison = reject?.status === "Completed" ? reject.comparison : null;
  const acceptComparison = accept?.status === "Completed" ? accept.comparison : null;
  const remaining = cookieList(rejectComparison?.remainingCookies)?.length;
  const addedAfterReject = cookieList(rejectComparison?.addedCookies)?.length;
  const addedAfterAccept = cookieList(acceptComparison?.addedCookies)?.length;
  const reviewCounts = { tracking: 0, functionalReview: 0, possibleIssue: 0, manualReview: 0, savesChoice: 0, unavailable: 0 };
  for (const { assessment } of cookies.reject ?? []) {
    const kind = assessment?.kind;
    if (assessment?.purpose === "analytics" || assessment?.purpose === "marketing") reviewCounts.tracking++;
    else if (kind === "manualReview" && assessment.catalogHint?.category === "Functional") reviewCounts.functionalReview++;
    else if (Object.hasOwn(reviewCounts, kind)) reviewCounts[kind]++;
    else reviewCounts.unavailable++;
  }
  const trackingRequestsAfterReject = (reject?.status === "Completed" ? reject.networkRequests ?? [] : [])
    .filter(request => request.assessment?.kind === "analytics" || request.assessment?.kind === "advertising")
    .reduce((total, request) => total + (request.occurrenceCount ?? 1), 0);
  const beforeIssues = cookies.before?.filter(cookie => cookie.assessment?.kind === "possibleIssue").length ?? 0;

  // Count classified hostnames once, only from the measurement before a choice.
  const externalDomains = groupExternalRequests(requests);
  const externalDomainCount = externalDomains.length;
  const domainLabel = externalDomainCount === 1 ? "external domain" : "external domains";

  const hasReviewItems = bannerFinding || beforeIssues > 0 || cookies.reject?.length > 0 ||
    cookies.reject === null || externalDomainCount > 0;

  return (
    <div className="tracking-summary">
      <table aria-label="Cookie counts by visitor choice">
        <thead><tr><th scope="col">Visitor choice</th><th scope="col">Cookies observed</th></tr></thead>
        <tbody>
          {scenarios.map(([key, label]) => {
            const observations = cookies[key];
            return (
              <tr key={key}>
                <th scope="row">{label}</th>
                <td>
                  {observations?.length > 0 ? (
                    <details className="tracking-cookie-count">
                      <summary aria-label={formatCookies(observations.length) + " · " + label}>
                        {observations.length}
                      </summary>
                      <ul>
                        {observations.map(cookie => (
                          <li key={cookie.id}><CookieDetails cookie={cookie} /></li>
                        ))}
                      </ul>
                    </details>
                  ) : observations?.length ?? "No measurement available"}
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
      {hasReviewItems && (
        <h3>What to review</h3>
      )}
      {bannerFinding}
      {cookies.reject?.length > 0 ? (
        <div className="tracking-cookie-review">
          <p>
            <strong>After “No” · {formatCookies(cookies.reject.length)} total.</strong>
            {remaining !== undefined && addedAfterReject !== undefined && (
              <> Of those, the scanner saw {remaining} before the choice and {addedAfterReject} only after “No”.</>
            )}
          </p>
          <ul aria-label="Cookie review after No">
            <li>{reviewCounts.savesChoice} likely used to remember the visitor’s choices</li>
            <li>{reviewCounts.tracking} identified as analytics or marketing{reviewCounts.tracking > 0 && " · Review these cookies"}</li>
            {reviewCounts.functionalReview > 0 && <li>{reviewCounts.functionalReview} listed as Functional in the registry · Manual review</li>}
            {reviewCounts.possibleIssue > 0 && <li>{reviewCounts.possibleIssue} with a possible issue</li>}
            {reviewCounts.manualReview > 0 && <li>{reviewCounts.manualReview} to review manually</li>}
            {reviewCounts.unavailable > 0 && <li>{reviewCounts.unavailable} without an assessment</li>}
          </ul>
          <p>Open the cookie count in the “No” row to see the reason for each assessment.</p>
        </div>
      ) : cookies.reject === null && (
        <p>The scanner has no cookie measurement for “No”. Open the comparisons to see whether the scanner could complete this step.</p>
      )}
      {trackingRequestsAfterReject > 0 && (
        <p>
          The scanner observed {trackingRequestsAfterReject} likely analytics or advertising
          {trackingRequestsAfterReject === 1 ? " request" : " requests"} after “No”.
          Open the network comparisons to review {trackingRequestsAfterReject === 1 ? "it" : "them"}.
        </p>
      )}
      {beforeIssues > 0 && (
        <p>Review {formatCookies(beforeIssues)} flagged before the visitor chose. Open that row to see the reasons.</p>
      )}
      {cookies.accept && addedAfterAccept > 0 && (
        <p>
          <strong>After “Yes” · {formatCookies(cookies.accept.length)} total.</strong>
          {" "}Of those, the scanner saw {addedAfterAccept} only after “Yes” when compared with the measurement before the choice.
        </p>
      )}
      {externalDomainCount > 0 && (
        <div className="tracking-domain-review">
          <h3>Network requests before the choice</h3>
          <p>
            The scanner observed requests to {externalDomainCount} {domainLabel}. The table above counts cookies separately.
            {" "}{externalDomains[0].reviewFirst
              ? "Start with the requests marked “Review first” and confirm whether they need to wait for consent."
              : "Open the list to see what the scanner could identify about these requests."}
          </p>
          <details>
            <summary>View {externalDomainCount} {domainLabel}</summary>
            <ul className="external-domain-list">
              {externalDomains.map(domain => (
                <li key={domain.name}>
                  <details open={domain.reviewFirst || undefined}>
                    <summary>
                      <span>{domain.name}</span>
                      {domain.reviewFirst && <span className="network-review-badge">Review first</span>}
                    </summary>
                    {domain.assessments.size === 0 ? <p>No request assessment is available.</p> : (
                      <ul>
                        {[...domain.assessments].sort(([, a], [, b]) =>
                          Number(b.reviewFirst) - Number(a.reviewFirst)).map(([key, assessment]) => (
                          <li key={key}>
                            <strong>{assessment.label}</strong>
                            {assessment.path && <> · <code>{assessment.path}</code></>}
                            <p>{assessment.reason}</p>
                          </li>
                        ))}
                      </ul>
                    )}
                  </details>
                </li>
              ))}
            </ul>
          </details>
        </div>
      )}
      <p className="tracking-note">These results describe what the scanner observed during this visit. GDPR compliance requires a separate assessment.</p>
    </div>
  );
}

export default function TrackingOverview({ scanId }) {
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    const controller = new AbortController();
    async function load() {
      const [cookies, network, reject, accept] = await Promise.allSettled([
        getCookieObservations(scanId, controller.signal),
        getNetworkObservations(scanId, controller.signal),
        getRejectResult(scanId, controller.signal),
        getAcceptResult(scanId, controller.signal),
      ]);
      if (controller.signal.aborted) return;

      setSnapshot({
        scanId,
        baselineCookies: cookieList(cookies.value?.observations),
        requests: Array.isArray(network.value?.observations) ? network.value.observations : null,
        scenarios: {
          reject: reject.value?.reject,
          accept: accept.value?.accept,
          scenarioLoadFailed: reject.status === "rejected" || accept.status === "rejected",
        },
      });
    }
    void load();
    return () => controller.abort();
  }, [scanId]);

  const current = snapshot?.scanId === scanId ? snapshot : null;
  const { reject, accept } = current?.scenarios ?? {};
  const cookies = current && {
    before: current.baselineCookies,
    reject: reject?.status === "Completed" ? cookieList(reject.cookies) : null,
    accept: accept?.status === "Completed" ? cookieList(accept.cookies) : null,
  };

  return (
    <ConsentFindings scanId={current?.scanId} scenarioResults={current?.scenarios}>
      {({ bannerFinding, analysis }) => (
        <section className="result-group tracking-overview" aria-label="Cookies and external services">
          <header className="result-group-heading"><h2>Cookies and external services</h2></header>
          {current ? (
            <TrackingSummary
              cookies={cookies} requests={current.requests} reject={reject} accept={accept} bannerFinding={bannerFinding}
            />
          ) : <p role="status">Loading the summary…</p>}
          <CookieInformationOverview scanId={scanId} compact />
          {current && (
            <div className="tracking-disclosures">
              <details>
                <summary>View external services</summary>
                <ThirdPartyOverviewLoader scanId={scanId} />
              </details>
              <details>
                <summary>View network requests and comparisons</summary>
                <div>
                  <ConsentResultLoader scanId={scanId} />
                  <div className="observation-card">
                    {current.requests
                      ? <NetworkObservations observations={current.requests} />
                      : <p>Network observations before consent are unavailable.</p>}
                  </div>
                  <RejectResult reject={reject} showCookies={false} />
                  <AcceptResult accept={accept} showCookies={false} />
                  {analysis}
                </div>
              </details>
            </div>
          )}
        </section>
      )}
    </ConsentFindings>
  );
}
