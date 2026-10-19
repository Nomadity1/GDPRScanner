import { useEffect, useState } from "react";
import { getConsentComparison } from "../api/scanApi";

export default function ConsentComparison({ scanId }) {
  const [result, setResult] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  useEffect(() => {
    if (!scanId) return;

    const controller = new AbortController();
    let active = true;

    async function loadResult() {
      setLoading(true);
      setError(null);
      setResult(null);

      try {
        const data = await getConsentComparison(scanId, controller.signal);

        if (active) setResult(data);
      } catch (err) {
        if (active && err.name !== "AbortError") {
          setError(err.message);
        }
      } finally {
        if (active) setLoading(false);
      }
    }

    void loadResult();

    return () => {
      active = false;
      controller.abort();
    };
  }, [scanId]);

  if (loading) return <p>Loading consent comparison...</p>;

  if (error) {
    return <p role="alert">{error}</p>;
  }

  if (!result) {
    return <p>Consent comparison is not available yet.</p>;
  }

  return (
    <section aria-labelledby="accept-comparison-heading">
      <h2 id="accept-comparison-heading">Accept consent results</h2>

      {!result.acceptClicked ? (
        <p role="status">
          Accept could not be completed:{" "}
          {result.acceptErrorMessage || "No Accept button was available."}
        </p>
      ) : (
        <p>Accept action completed.</p>
      )}

      <h3>Cookie counts</h3>
      <ul>
        <li>Before consent: {result.beforeConsentCookieCount}</li>
        <li>After reject: {result.rejectedCookieCount}</li>
        <li>After accept: {result.acceptedCookieCount}</li>
      </ul>

      <DifferenceList
        title="Cookies added after Accept"
        items={result.cookiesAddedAfterAccept}
      />

      <DifferenceList
        title="Cookies removed after Accept"
        items={result.cookiesRemovedAfterAccept}
      />

      <DifferenceList
        title="Cookies unchanged after Accept"
        items={result.cookiesUnchangedAfterAccept}
      />

      <DifferenceList
        title="Network requests added compared with Reject"
        items={result.requestsAddedAfterAccept}
      />

      <DifferenceList
        title="Network requests removed compared with Reject"
        items={result.requestsRemovedAfterAccept}
      />
    </section>
  );
}

function DifferenceList({ title, items = [] }) {
  return (
    <section>
      <h3>{title}</h3>

      {items.length === 0 ? (
        <p>No differences found.</p>
      ) : (
        <ul>
          {items.map((item) => (
            <li key={item}>{item}</li>
          ))}
        </ul>
      )}
    </section>
  );
}
