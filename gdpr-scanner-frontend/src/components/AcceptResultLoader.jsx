import { useEffect, useState } from "react";
import { getAcceptResult } from "../api/scanApi";
import AcceptResult from "./AcceptResult";

const RETRY_INTERVAL_MS = 2000;
const MAX_WAIT_MS = 90000;

export default function AcceptResultLoader({ scanId }) {
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    if (!scanId) return undefined;

    const controller = new AbortController();
    let active = true;
    let retryTimer;
    const startedAt = Date.now();

    async function load() {
      try {
        const result = await getAcceptResult(scanId, controller.signal);

        if (!active) return;

        // The endpoint may return HTTP 200 before Accept is saved.
        if (result.accept) {
          setSnapshot({
            scanId,
            result,
            error: null,
            timedOut: false,
          });
          return;
        }

        scheduleRetry();
      } catch (error) {
        if (!active || error.name === "AbortError") return;

        // A temporary 404 may mean the result is not saved yet.
        // Other errors are retried too, until the time limit.
        scheduleRetry(error);
      }
    }
    function scheduleRetry(error = null) {
      if (Date.now() - startedAt >= MAX_WAIT_MS) {
        setSnapshot({
          scanId,
          result: null,
          error: error?.message ?? null,
          timedOut: true,
        });
        return;
      }

      retryTimer = setTimeout(load, RETRY_INTERVAL_MS);
    }
    void load();

    return () => {
      active = false;
      controller.abort();
      clearTimeout(retryTimer);
    };
  }, [scanId]);

  if (!scanId) return null;

  // Never display the previous scan's result for a new scan ID.
  const current = snapshot?.scanId === scanId ? snapshot : null;

  if (!current) {
    return (
      <section className="accept-card" aria-label="Accept result">
        <h2>After Accept</h2>
        <p role="status">Waiting for the Accept result...</p>
      </section>
    );
  }

  if (current.timedOut) {
    return (
      <section className="accept-card" aria-label="Accept result">
        <h2>After Accept</h2>
        <p role="alert">
          The Accept result was not available within 90 seconds.
          {current.error
            ? ` Last error: ${current.error}`
            : " Check the scan status and server logs."}
        </p>
      </section>
    );
  }

  return <AcceptResult accept={current.result.accept} />;
}
