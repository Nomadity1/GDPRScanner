import { useId } from "react";
import ConsentStateBadge from "./ConsentStateBadge";
import { countNetworkRequests } from "./countNetworkRequests";
import "./NetworkObservations.css";

/** Summarizes the initial network measurement and keeps every captured request available for inspection. */
export default function NetworkObservations({ observations = [], title = "Network requests — Before consent" }) {
  const headingId = useId();
  const requestCount = countNetworkRequests(observations);
  const uniqueDomains = new Set(observations
    .map(request => request.domain?.toLowerCase())
    .filter(Boolean)).size;

  return (
    <section aria-labelledby={headingId}>
      <h2 id={headingId}>{title}</h2>

      <dl className="network-summary">
        <div><dt>Requests</dt><dd>{requestCount}</dd></div>
        <div><dt>Unique domains</dt><dd>{uniqueDomains}</dd></div>
      </dl>

      {observations.length === 0 ? (
        <p>No network requests were observed.</p>
      ) : (
        <details className="network-request-details">
          <summary>View all network requests ({requestCount})</summary>
          <ul>
            {observations.map((request) => (
              <li key={request.id}>
                <span>{request.domain || "Domain unavailable"}</span>
                {" — "}
                <span>{request.resourceType}</span>{" "}
                <ConsentStateBadge consentState={request.consentState} />
                {" · "}{request.partyType === "FirstParty" ? "First party"
                  : request.partyType === "ThirdParty" ? "Third party" : "Unknown party"}
                {request.occurrenceCount > 1 && <> · {request.occurrenceCount} occurrences</>}
                {request.requestUrl && <div>{request.requestUrl}</div>}
              </li>
            ))}
          </ul>
        </details>
      )}
    </section>
  );
}
