import ConsentStateBadge from "./ConsentStateBadge";

export default function NetworkObservations({ observations = [] }) {
  return (
    <section aria-labelledby="network-observations-heading">
      <h2 id="network-observations-heading">Network requests</h2>

      {observations.length === 0 ? (
        <p>No network requests were observed.</p>
      ) : (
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
      )}
    </section>
  );
}
