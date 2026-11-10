import { useId } from "react";
import CookieDetails from "./CookieDetails";

export default function CookieObservations({ observations = [], title }) {
  const headingId = useId();
  return (
    <section aria-labelledby={headingId}>
      {title ? <h3 id={headingId}>{title}</h3> : <h2 id={headingId}>Cookies</h2>}

      {observations === null ? (
        <p>No cookie measurement is available for this scenario.</p>
      ) : observations.length === 0 ? (
        <p>No cookies were observed.</p>
      ) : (
        <ul>
          {observations.map((cookie) => (
            <li key={cookie.id}>
              <CookieDetails cookie={cookie} />
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
