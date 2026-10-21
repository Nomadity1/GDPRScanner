import { useEffect, useState } from "react";
import { getConsentComparison } from "../api/scanApi";

const RETRY_INTERVAL_MS = 2000;
const MAX_WAIT_MS = 90000;

export default function ConsentComparison({ scanId }) {
  const [comparison, setComparison] = useState(() => ({
    scanId,
    result: null,
    loading: Boolean(scanId),
    error: null,
    timedOut: false,
  }));
  const currentComparison =
    comparison.scanId === scanId
      ? comparison
      : {
          result: null,
          loading: Boolean(scanId),
          error: null,
          timedOut: false,
        };
  const { result, loading, error, timedOut } = currentComparison;

  useEffect(() => {
    if (!scanId) {
      return undefined;
    }

    const controller = new AbortController();
    let active = true;
    let retryTimer;
    const startedAt = Date.now();

    async function loadResult() {
      try {
        const data = await getConsentComparison(scanId, controller.signal);

        if (!active) return;

        if (data) {
          setComparison({
            scanId,
            result: data,
            loading: false,
            error: null,
            timedOut: false,
          });
          return;
        }

        if (Date.now() - startedAt >= MAX_WAIT_MS) {
          setComparison({
            scanId,
            result: null,
            loading: false,
            error: null,
            timedOut: true,
          });
          return;
        }

        retryTimer = setTimeout(loadResult, RETRY_INTERVAL_MS);
      } catch (err) {
        if (!active || err.name === "AbortError") return;

        if (Date.now() - startedAt >= MAX_WAIT_MS) {
          setComparison({
            scanId,
            result: null,
            loading: false,
            error: err.message || "Could not load the consent comparison.",
            timedOut: false,
          });
          return;
        }

        retryTimer = setTimeout(loadResult, RETRY_INTERVAL_MS);
      }
    }

    void loadResult();

    return () => {
      active = false;
      controller.abort();
      clearTimeout(retryTimer);
    };
  }, [scanId]);

  if (loading) {
    return <p>Loading Accept consent results...</p>;
  }

  if (error) {
    return <p role="alert">{error}</p>;
  }

  if (timedOut || !result) {
    return (
      <section aria-labelledby="accept-comparison-heading">
        <h2 id="accept-comparison-heading">Accept consent results</h2>
        <p role="status">
          The Accept comparison was not available within the expected time.
          Check the scan status and server logs.
        </p>
      </section>
    );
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
        <li>After Reject: {result.rejectedCookieCount}</li>
        <li>After Accept: {result.acceptedCookieCount}</li>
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

      <p>
        Network differences describe observations during the measured scenarios.
        They do not by themselves prove that a request was blocked.
      </p>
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
