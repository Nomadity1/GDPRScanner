import { useId } from "react";
import CookieDetails from "./CookieDetails";

export default function CookieObservations({ observations = [] }) {
  const headingId = useId();
  return (
    <section aria-labelledby={headingId}>
      <h2 id={headingId}>Cookies</h2>

      {observations.length === 0 ? (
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
