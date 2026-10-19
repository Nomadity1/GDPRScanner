import ConsentStateBadge from "./ConsentStateBadge";
import "./NetworkObservations.css";

/** Summarizes the initial network measurement and keeps every captured request available for inspection. */
export default function NetworkObservations({ observations = [] }) {
  // Repeated requests count individually; domain names are counted once regardless of casing.
  const uniqueDomains = new Set(observations.map((request) => request.domain.toLowerCase())).size;

  return (
    <section aria-labelledby="network-observations-heading">
      <h2 id="network-observations-heading">Network requests — Before consent</h2>

      <dl className="network-summary">
        <div><dt>Requests</dt><dd>{observations.length}</dd></div>
        <div><dt>Unique domains</dt><dd>{uniqueDomains}</dd></div>
      </dl>

      {observations.length === 0 ? (
        <p>No network requests were observed.</p>
      ) : (
        <details className="network-request-details">
          <summary>View all network requests ({observations.length})</summary>
          <ul>
            {observations.map((request) => (
              <li key={request.id}>
                <span>{request.domain}</span>
                {" — "}
                <span>{request.resourceType}</span>{" "}
                <ConsentStateBadge consentState={request.consentState} />
              </li>
            ))}
          </ul>
        </details>
      )}
    </section>
  );
}
