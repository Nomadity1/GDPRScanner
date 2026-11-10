import { useEffect, useState } from "react";
import { getAcceptResult, getCookieObservations, getNetworkObservations, getRejectResult } from "../api/scanApi";
import AcceptResult from "./AcceptResult";
import ConsentFindings from "./ConsentFindings";
import ConsentResultLoader from "./ConsentResultLoader";
import CookieInformationOverview from "./CookieInformationOverview";
import CookieObservations from "./CookieObservations";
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

function TrackingSummary({ cookies, requests, reject, accept }) {
  const rejectComparison = reject?.status === "Completed" ? reject.comparison : null;
  const acceptComparison = accept?.status === "Completed" ? accept.comparison : null;
  const remaining = cookieList(rejectComparison?.remainingCookies)?.length;
  const addedAfterReject = cookieList(rejectComparison?.addedCookies)?.length;
  const addedAfterAccept = cookieList(acceptComparison?.addedCookies)?.length;

  // Count classified hostnames once, only from the measurement before a choice.
  const externalDomains = new Set(requests
    ?.filter(request => request.partyType === "ThirdParty" && request.domain)
    .map(request => request.domain.toLowerCase())).size;

  const hasReviewItems = cookies.reject?.length > 0 || cookies.reject === null || externalDomains > 0;

  return (
    <div className="tracking-summary">
      <table aria-label="Cookie counts by visitor choice">
        <thead><tr><th scope="col">Visitor choice</th><th scope="col">Cookies observed</th></tr></thead>
        <tbody>
          {scenarios.map(([key, label]) => (
            <tr key={key}><th scope="row">{label}</th><td>{cookies[key]?.length ?? "No measurement available"}</td></tr>
          ))}
        </tbody>
      </table>
      {hasReviewItems && (
        <h3>What to review</h3>
      )}
      {cookies.reject?.length > 0 ? (
        <p>
          <strong>Start with the cookies observed after “No”.</strong>{" "}
          {remaining !== undefined && addedAfterReject !== undefined
            ? "The scanner saw " + formatCookies(remaining) + " both before and after “No”, and " + formatCookies(addedAfterReject) + " only after “No”. "
            : "The scanner saw " + formatCookies(cookies.reject.length) + " after the visitor said no. "}
          Check what these cookies are used for and whether they require consent.
        </p>
      ) : cookies.reject === null && (
        <p>The scanner has no cookie measurement for “No”. Open the comparisons to see whether the scanner could complete this step.</p>
      )}
      {externalDomains > 0 && (
        <p>
          <strong>Review requests to external domains before the choice.</strong>{" "}
          The scanner observed requests to {externalDomains} {externalDomains === 1 ? "external domain" : "external domains"} before the visitor chose.
          {" "}Check what these requests are used for and whether they need to wait for consent.
        </p>
      )}
      {addedAfterAccept > 0 && (
        <p>The scanner saw {formatCookies(addedAfterAccept)} after “Yes” that it did not see before the choice.</p>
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
    <section className="result-group tracking-overview" aria-label="Cookies and external services">
      <header className="result-group-heading"><h2>Cookies and external services</h2></header>
      {current ? (
        <TrackingSummary cookies={cookies} requests={current.requests} reject={reject} accept={accept} />
      ) : <p role="status">Loading the summary…</p>}
      <CookieInformationOverview scanId={scanId} compact />
      {current && (
        <div className="tracking-disclosures">
          <details>
            <summary>View cookies</summary>
            {scenarios.map(([key, label]) => (
              <CookieObservations key={key} title={label} observations={cookies[key]} />
            ))}
          </details>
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
              <ConsentFindings scanId={scanId} scenarioResults={current.scenarios} />
            </div>
          </details>
        </div>
      )}
    </section>
  );
}
