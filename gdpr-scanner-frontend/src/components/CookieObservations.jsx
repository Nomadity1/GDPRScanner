import ConsentStateBadge from "./ConsentStateBadge";

export default function CookieObservations({ observations = [] }) {
  return (
    <section aria-labelledby="cookie-observations-heading">
      <h2 id="cookie-observations-heading">Cookies</h2>

      {observations.length === 0 ? (
        <p>No cookies were observed.</p>
      ) : (
        <ul>
          {observations.map((cookie) => (
            <li key={cookie.id}>
              <strong>{cookie.name}</strong>
              {" — "}
              {cookie.domain}{" "}
              <ConsentStateBadge consentState={cookie.consentState} />
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
